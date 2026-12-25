using Bubox.Application.DTOs.Order;
using Bubox.Application.Exceptions;
using Bubox.Application.Interfaces;
using Bubox.Domain.Constants;
using Bubox.Domain.Interfaces;

namespace Bubox.Application.Services;

public class OrderAdminService(
    IOrderRepository orderRepository,
    IOrderUnitOfWorkFactory unitOfWorkFactory,
    ISettingsService settingsService,
    IPaymentGateway paymentGateway,
    IDeliveryRepository deliveryRepository,
    OrderStatusEngine statusEngine) : IOrderAdminService
{
    private const string NotOwnDelivery = "Kiriman ini bukan tugas Anda. Hubungi admin bila drivernya perlu diganti.";

    public async Task<PagedResult<OrderSummaryDto>> SearchOrdersAsync(OrderSearchRequest request)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            status = request.Status.Trim().ToUpperInvariant();
            if (!OrderStatusCodes.All.Contains(status))
            {
                throw new InvalidOrderException($"Status '{request.Status}' tidak dikenal.");
            }
        }

        // Filter tanggal dibuat memakai tanggal lokal (zona waktu setting), lalu dikonversi ke UTC
        var settings = await settingsService.GetEffectiveOrderSettingsAsync();
        DateTime? ToUtc(DateOnly? date) => date.HasValue
            ? TimeZoneInfo.ConvertTimeToUtc(OrderMapper.ToDbDate(date.Value), settings.TimeZone)
            : null;

        var rows = (await orderRepository.SearchAsync(new OrderSearchFilter
        {
            StatusCode = status,
            DeliveryDate = request.DeliveryDate.HasValue ? OrderMapper.ToDbDate(request.DeliveryDate.Value) : null,
            CreatedFromUtc = ToUtc(request.CreatedFrom),
            CreatedToUtc = ToUtc(request.CreatedTo?.AddDays(1)),
            Search = request.Search,
            Page = page,
            PageSize = pageSize
        })).ToList();

        return new PagedResult<OrderSummaryDto>(
            Items: rows.Select(OrderMapper.ToSummary).ToList(),
            Page: page,
            PageSize: pageSize,
            TotalCount: rows.Count == 0 ? 0 : rows[0].TotalCount);
    }

    public async Task<DailyProductionDto> GetDailyProductionAsync(DateOnly date)
    {
        var orders = await LoadDailyAsync(date, OrderDayStatusCodes.Production, fulfillmentType: null);

        var menus = orders
            .SelectMany(o => o.Items)
            .GroupBy(i => new { i.MenuId, i.MenuName, i.CategoryName })
            .Select(g => new ProductionMenuSummaryDto(g.Key.MenuId, g.Key.MenuName, g.Key.CategoryName, g.Sum(i => i.Qty)))
            .OrderBy(m => m.CategoryName)
            .ThenBy(m => m.MenuName)
            .ToList();

        return new DailyProductionDto(
            Date: date,
            TotalOrders: orders.Count,
            TotalPortions: menus.Sum(m => m.TotalQty),
            Menus: menus,
            Orders: orders);
    }

    public async Task<DailyDeliveriesDto> GetDailyDeliveriesAsync(DateOnly date, OrderActor actor)
    {
        var deliveries = await LoadDailyAsync(date, OrderDayStatusCodes.Production, FulfillmentTypes.Delivery);
        if (actor.IsDriverOnly)
        {
            deliveries = deliveries.Where(d => d.DriverUserId == actor.UserId).ToList();
        }

        return new DailyDeliveriesDto(date, deliveries);
    }

    public async Task UpdateDayStatusAsync(Guid orderDayId, string statusCode, OrderActor actor)
    {
        var target = statusCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!OrderDayStatusCodes.ManualProgress.Contains(target))
        {
            throw new InvalidOrderException(
                $"Status '{statusCode}' tidak dapat di-set manual. Gunakan CancelDayByAdmin untuk pembatalan force majeure.");
        }

        var nowUtc = DateTime.UtcNow;
        var dayRef = await orderRepository.GetDayByIdAsync(orderDayId)
            ?? throw new OrderNotFoundException("Hari kirim tidak ditemukan.");

        await using var uow = await unitOfWorkFactory.BeginAsync();
        var order = await uow.LockOrderAsync(dayRef.OrderId)
            ?? throw new OrderNotFoundException();
        var days = await uow.GetDaysAsync(order.Id);
        var day = days.First(d => d.Id == orderDayId);

        if (target is OrderDayStatusCodes.OutForDelivery or OrderDayStatusCodes.Delivered
            && order.FulfillmentType != FulfillmentTypes.Delivery)
        {
            throw new InvalidStatusTransitionException("Pesanan ini diambil sendiri (PICKUP), bukan diantar.");
        }

        if (target == OrderDayStatusCodes.PickedUp && order.FulfillmentType != FulfillmentTypes.Pickup)
        {
            throw new InvalidStatusTransitionException("Pesanan ini diantar (DELIVERY), bukan diambil sendiri.");
        }

        await statusEngine.ChangeDayStatusAsync(uow, day, target, actor, null, nowUtc);

        // Driver hanya boleh memberangkatkan & menyelesaikan kiriman yang ditugaskan kepadanya; admin boleh semua
        var ownDeliveryOnly = !actor.HasAnyRole(RoleConstants.Codes.Admin, RoleConstants.Codes.SuperAdmin);
        if (target == OrderDayStatusCodes.OutForDelivery)
        {
            // Berangkat: bekukan zona & driver saat ini supaya riwayat tidak ikut berubah bila pemetaan diganti
            var driverId = await uow.DispatchDayAsync(day.Id, nowUtc)
                ?? throw new DriverNotAssignedException();
            if (ownDeliveryOnly && driverId != actor.UserId)
            {
                throw new ForbiddenStatusTransitionException(NotOwnDelivery);
            }
        }
        else if (target == OrderDayStatusCodes.Delivered && ownDeliveryOnly)
        {
            // Drivernya sudah dibekukan saat berangkat
            var assignment = (await deliveryRepository.GetDayAssignmentsAsync([day.Id])).FirstOrDefault();
            if (assignment?.DriverUserId != actor.UserId)
            {
                throw new ForbiddenStatusTransitionException(NotOwnDelivery);
            }
        }

        await statusEngine.SyncOrderWithDaysAsync(uow, order, days, actor.UserId, nowUtc);
        await uow.CommitAsync();
    }

    public async Task MarkDayReadyAsync(Guid orderDayId, OrderActor actor)
    {
        var nowUtc = DateTime.UtcNow;
        var dayRef = await orderRepository.GetDayByIdAsync(orderDayId)
            ?? throw new OrderNotFoundException("Hari kirim tidak ditemukan.");

        await using var uow = await unitOfWorkFactory.BeginAsync();
        var order = await uow.LockOrderAsync(dayRef.OrderId)
            ?? throw new OrderNotFoundException();
        var days = await uow.GetDaysAsync(order.Id);
        var day = days.First(d => d.Id == orderDayId);

        // Sudah siap atau lebih lanjut (berangkat / diterima / diambil): tidak ada yang perlu diubah
        if (day.StatusCode is OrderDayStatusCodes.Ready or OrderDayStatusCodes.OutForDelivery
            or OrderDayStatusCodes.Delivered or OrderDayStatusCodes.PickedUp)
        {
            return;
        }

        if (day.StatusCode == OrderDayStatusCodes.Confirmed)
        {
            await statusEngine.ChangeDayStatusAsync(uow, day, OrderDayStatusCodes.Preparing, actor, null, nowUtc);
        }
        // Status lain (belum dibayar / batal) ditolak state machine dengan pesan yang jelas
        await statusEngine.ChangeDayStatusAsync(uow, day, OrderDayStatusCodes.Ready, actor, null, nowUtc);

        await statusEngine.SyncOrderWithDaysAsync(uow, order, days, actor.UserId, nowUtc);
        await uow.CommitAsync();
    }

    public async Task CancelDayByAdminAsync(Guid orderDayId, string reason, OrderActor actor)
    {
        var cleanReason = RequireReason(reason);
        var nowUtc = DateTime.UtcNow;
        var dayRef = await orderRepository.GetDayByIdAsync(orderDayId)
            ?? throw new OrderNotFoundException("Hari kirim tidak ditemukan.");

        await using var uow = await unitOfWorkFactory.BeginAsync();
        var order = await uow.LockOrderAsync(dayRef.OrderId)
            ?? throw new OrderNotFoundException();
        var days = await uow.GetDaysAsync(order.Id);
        var day = days.First(d => d.Id == orderDayId);

        if (!OrderDayStatusCodes.AdminCancellable.Contains(day.StatusCode))
        {
            throw new InvalidStatusTransitionException(
                day.StatusCode == OrderDayStatusCodes.Scheduled
                    ? "Pesanan belum dibayar. Batalkan pesanan lewat CancelOrderByAdmin."
                    : $"Hari kirim dengan status {day.StatusCode} tidak dapat dibatalkan.");
        }

        await statusEngine.ChangeDayStatusAsync(uow, day, OrderDayStatusCodes.CancelledByAdmin, actor, cleanReason, nowUtc,
            requiresManualRefund: true);
        await statusEngine.SyncOrderWithDaysAsync(uow, order, days, actor.UserId, nowUtc);
        await uow.CommitAsync();
    }

    public async Task CancelOrderByAdminAsync(Guid orderId, string reason, OrderActor actor)
    {
        var cleanReason = RequireReason(reason);
        var nowUtc = DateTime.UtcNow;
        string? unpaidOrderNumber = null;

        await using (var uow = await unitOfWorkFactory.BeginAsync())
        {
            var order = await uow.LockOrderAsync(orderId)
                ?? throw new OrderNotFoundException();
            var days = await uow.GetDaysAsync(order.Id);

            if (order.StatusCode == OrderStatusCodes.AwaitingPayment)
            {
                await statusEngine.CloseUnpaidOrderAsync(uow, order, days, OrderStatusCodes.CancelledByAdmin, actor, cleanReason, nowUtc);
                unpaidOrderNumber = order.OrderNumber;
            }
            else if (order.StatusCode is OrderStatusCodes.Paid or OrderStatusCodes.InProgress)
            {
                // Force majeure: semua hari yang belum selesai dibatalkan, refund manual di luar sistem
                var cancellable = days.Where(d => OrderDayStatusCodes.AdminCancellable.Contains(d.StatusCode)).ToList();
                if (cancellable.Count == 0)
                {
                    throw new InvalidStatusTransitionException("Tidak ada hari kirim yang masih bisa dibatalkan.");
                }

                foreach (var day in cancellable)
                {
                    await statusEngine.ChangeDayStatusAsync(uow, day, OrderDayStatusCodes.CancelledByAdmin, actor, cleanReason, nowUtc,
                        requiresManualRefund: true);
                }

                await statusEngine.SyncOrderWithDaysAsync(uow, order, days, actor.UserId, nowUtc);
            }
            else
            {
                throw new InvalidStatusTransitionException($"Pesanan dengan status {order.StatusCode} tidak dapat dibatalkan.");
            }

            await uow.CommitAsync();
        }

        if (unpaidOrderNumber != null)
        {
            await paymentGateway.TryExpireTransactionAsync(unpaidOrderNumber);
        }
    }

    public async Task MarkPaymentRefundedAsync(Guid orderId, string? note, OrderActor actor)
    {
        var cleanNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (cleanNote?.Length > 300)
        {
            throw new InvalidOrderException("Catatan refund maksimal 300 karakter.");
        }

        var nowUtc = DateTime.UtcNow;
        await using var uow = await unitOfWorkFactory.BeginAsync();
        var order = await uow.LockOrderAsync(orderId)
            ?? throw new OrderNotFoundException();
        var payment = await uow.GetPaymentAsync(order.Id);

        if (payment is not { NeedsReview: true })
        {
            throw new InvalidOrderException(payment?.RefundedAt != null
                ? "Pembayaran ini sudah ditandai direfund."
                : "Tidak ada pembayaran yang perlu ditinjau di pesanan ini.");
        }

        if (OrderStatusCodes.PaidOrLater.Contains(order.StatusCode))
        {
            throw new InvalidOrderException(
                "Pesanan ini masih berjalan. Batalkan pesanannya dulu, lalu tandai refund pembayarannya.");
        }

        // Nominal tidak cocok: pesanan masih menunggu bayar. Uangnya dikembalikan, jadi pesanannya ikut ditutup.
        if (order.StatusCode == OrderStatusCodes.AwaitingPayment)
        {
            var days = await uow.GetDaysAsync(order.Id);
            await statusEngine.CloseUnpaidOrderAsync(uow, order, days, OrderStatusCodes.CancelledByAdmin, actor,
                "Pembayaran tidak sesuai dan sudah dikembalikan.", nowUtc);
        }

        payment.NeedsReview = false;
        payment.RefundedAt = nowUtc;
        payment.RefundedBy = actor.UserId;
        payment.RefundNote = cleanNote;
        payment.UpdatedAt = nowUtc;
        await uow.UpdatePaymentAsync(payment);
        await uow.CommitAsync();
    }

    private async Task<List<DailyOrderDayDto>> LoadDailyAsync(DateOnly date, IReadOnlySet<string> statuses, string? fulfillmentType)
    {
        var rows = (await orderRepository.GetDaysByDeliveryDateAsync(OrderMapper.ToDbDate(date), statuses.ToList(), fulfillmentType)).ToList();
        var items = (await orderRepository.GetItemsByDayIdsAsync(rows.Select(r => r.OrderDayId).ToList()))
            .GroupBy(i => i.OrderDayId)
            .ToDictionary(g => g.Key, g => g.Select(OrderMapper.ToDto).ToList());

        return rows.Select(r => new DailyOrderDayDto(
            OrderDayId: r.OrderDayId,
            OrderId: r.OrderId,
            OrderNumber: r.OrderNumber,
            CustomerName: r.CustomerName,
            FulfillmentType: r.FulfillmentType,
            StatusCode: r.StatusCode,
            Address: OrderMapper.DeserializeAddress(r.AddressSnapshot),
            Notes: r.Notes,
            Items: items.TryGetValue(r.OrderDayId, out var list) ? list : [],
            ZoneName: r.ZoneName,
            DriverUserId: r.DriverUserId,
            DriverName: r.DriverName,
            AssignmentSource: r.AssignmentSource,
            Outlet: OrderMapper.DeserializeOutlet(r.OutletSnapshot))).ToList();
    }

    private static string RequireReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidOrderException("Alasan pembatalan wajib diisi.");
        }

        var clean = reason.Trim();
        return clean.Length > 500 ? clean[..500] : clean;
    }
}
