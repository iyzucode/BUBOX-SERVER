using Bubox.Application.DTOs.Order;
using Bubox.Application.Exceptions;
using Bubox.Application.Interfaces;
using Bubox.Application.Services.Export;
using Bubox.Domain.Constants;
using Bubox.Domain.Interfaces;

namespace Bubox.Application.Services;

/// <summary>
/// Laporan Penjualan: uang masuk dihitung menurut tanggal bayar, refund menurut tanggal refund dilakukan,
/// porsi & menu terlaris menurut tanggal kirim.
/// Ongkir, biaya layanan, dan pajak dipisahkan dari penjualan bersih. Laba kotor = penjualan bersih − HPP,
/// keduanya menurut tanggal bayar.
/// </summary>
public class SalesReportService(ISalesReportRepository repository, ISettingsService settingsService) : ISalesReportService
{
    private const int MaxRangeDays = 366;
    private const int DefaultRangeDays = 30;

    private sealed record Period(DateOnly From, DateOnly To, string? Fulfillment, OrderSettings Settings)
    {
        public int Days => To.DayNumber - From.DayNumber + 1;
        public DateOnly PreviousFrom => From.AddDays(-Days);
        public DateOnly PreviousTo => From.AddDays(-1);
    }

    public async Task<SalesReportDto> GetReportAsync(SalesReportRequest request, bool includeProfit)
    {
        var period = await ParseAsync(request);
        return await BuildAsync(period, includeProfit);
    }

    public async Task<AdminExportFile> ExportAsync(SalesReportRequest request, bool includeProfit)
    {
        var period = await ParseAsync(request);
        var report = await BuildAsync(period, includeProfit);
        var range = ToRange(period, period.From, period.To);
        var transactions = await repository.GetTransactionsAsync(range);
        var refunds = await repository.GetRefundsAsync(range);
        var tz = period.Settings.TimeZone;

        var file = XlsxWriter.Build(
        [
            SummarySheet(report, period.Fulfillment),
            DailySheet(report, includeProfit),
            MenuSheet(report, includeProfit),
            TransactionSheet(transactions, tz),
            RefundSheet(refunds, tz)
        ]);
        return new AdminExportFile(file, $"laporan-penjualan_{period.From:yyyy-MM-dd}_{period.To:yyyy-MM-dd}.xlsx");
    }

    // ==========================================
    // Perhitungan
    // ==========================================

    private async Task<Period> ParseAsync(SalesReportRequest request)
    {
        var settings = await settingsService.GetEffectiveOrderSettingsAsync();
        var today = settings.GetLocalToday(DateTime.UtcNow);

        // Tanggal bayar tidak mungkin di masa depan; dipotong agar periode pembanding sama panjang
        var to = request.DateTo is { } dateTo && dateTo < today ? dateTo : today;
        var from = request.DateFrom ?? to.AddDays(1 - DefaultRangeDays);
        if (from > to)
        {
            throw new InvalidOrderException("Tanggal awal tidak boleh setelah tanggal akhir atau hari ini.");
        }
        if (to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
        {
            throw new InvalidOrderException($"Rentang tanggal maksimal {MaxRangeDays} hari.");
        }

        var fulfillment = string.IsNullOrWhiteSpace(request.Fulfillment) ? null : request.Fulfillment.Trim().ToUpperInvariant();
        if (fulfillment != null && !FulfillmentTypes.All.Contains(fulfillment))
        {
            throw new InvalidOrderException("Metode pemesanan harus DELIVERY atau PICKUP.");
        }

        return new Period(from, to, fulfillment, settings);
    }

    private static SalesReportRange ToRange(Period period, DateOnly from, DateOnly to) => new(
        LocalMidnightUtc(from, period.Settings.TimeZone),
        LocalMidnightUtc(to.AddDays(1), period.Settings.TimeZone),
        from.ToDateTime(TimeOnly.MinValue),
        to.ToDateTime(TimeOnly.MinValue),
        period.Settings.TimeZoneId,
        period.Fulfillment);

    private static DateTime LocalMidnightUtc(DateOnly date, TimeZoneInfo tz) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), tz);

    private static DateTime ToLocal(DateTime utc, TimeZoneInfo tz) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz);

    private async Task<SalesReportDto> BuildAsync(Period period, bool includeProfit)
    {
        // Periode ini & pembandingnya berurutan, jadi cukup sekali ambil
        var both = ToRange(period, period.PreviousFrom, period.To);
        var salesTask = repository.GetDailySalesAsync(both);
        var portionTask = repository.GetDailyPortionsAsync(both);
        var costTask = includeProfit
            ? repository.GetDailyCostsAsync(both)
            : Task.FromResult<IReadOnlyList<SalesCostRow>>([]);
        var refundTask = repository.GetRefundsAsync(both);
        var menuTask = repository.GetMenuSalesAsync(ToRange(period, period.From, period.To));
        var pendingTask = repository.GetPendingRefundsAsync(period.Fulfillment);
        await Task.WhenAll(salesTask, portionTask, costTask, refundTask, menuTask, pendingTask);

        var tz = period.Settings.TimeZone;
        var sales = (await salesTask).ToDictionary(r => OrderMapper.ToDateOnly(r.Date));
        var portions = (await portionTask).ToDictionary(r => OrderMapper.ToDateOnly(r.Date), r => r.Portions);
        var costs = (await costTask).ToDictionary(r => OrderMapper.ToDateOnly(r.Date));
        var refunds = (await refundTask)
            .Select(r => (Date: DateOnly.FromDateTime(ToLocal(r.RefundedAt, tz)), Row: r))
            .ToList();
        var refundByDate = refunds.GroupBy(r => r.Date).ToDictionary(g => g.Key, g => g.Sum(r => r.Row.Amount));

        var daily = Enumerable.Range(0, period.Days)
            .Select(i => period.From.AddDays(i))
            .Select(date =>
            {
                var row = sales.GetValueOrDefault(date);
                var refund = refundByDate.GetValueOrDefault(date);
                var menuSales = row?.MenuSales ?? 0;
                var discount = row?.Discount ?? 0;
                var net = menuSales - discount - refund;
                return new SalesDailyDto(date, row?.Orders ?? 0, portions.GetValueOrDefault(date), menuSales, discount, refund,
                    net, includeProfit ? net - (costs.GetValueOrDefault(date)?.Cost ?? 0) : null);
            })
            .ToList();

        var pending = await pendingTask;
        return new SalesReportDto(
            DateFrom: period.From,
            DateTo: period.To,
            PreviousFrom: period.PreviousFrom,
            PreviousTo: period.PreviousTo,
            Current: Totals(period.From, period.To),
            Previous: Totals(period.PreviousFrom, period.PreviousTo),
            Daily: daily,
            Menus: (await menuTask)
                .Select(m => new SalesMenuDto(m.MenuId, m.MenuName, m.CategoryName, m.Portions, m.Sales, m.IsActive,
                    includeProfit ? m.Sales - m.Cost : null))
                .ToList(),
            PendingRefundDays: pending.Days,
            PendingRefundAmount: pending.Amount,
            EstimatedRefunds: refunds.Count(r => r.Date >= period.From && r.Row.IsEstimated),
            PortionsWithoutCost: includeProfit
                ? costs.Where(c => c.Key >= period.From).Sum(c => c.Value.PortionsWithoutCost)
                : null);

        SalesTotalsDto Totals(DateOnly from, DateOnly to)
        {
            var rows = sales.Where(s => s.Key >= from && s.Key <= to).Select(s => s.Value).ToList();
            var orders = rows.Sum(r => r.Orders);
            var menuSales = rows.Sum(r => r.MenuSales);
            var discount = rows.Sum(r => r.Discount);
            var refund = refundByDate.Where(r => r.Key >= from && r.Key <= to).Sum(r => r.Value);
            var net = menuSales - discount - refund;
            var deliveryFee = rows.Sum(r => r.DeliveryFee);
            var serviceFee = rows.Sum(r => r.ServiceFee);
            var tax = rows.Sum(r => r.Tax);
            decimal? cost = includeProfit ? costs.Where(c => c.Key >= from && c.Key <= to).Sum(c => c.Value.Cost) : null;
            return new SalesTotalsDto(
                Orders: orders,
                Portions: portions.Where(p => p.Key >= from && p.Key <= to).Sum(p => p.Value),
                MenuSales: menuSales,
                Discount: discount,
                Refund: refund,
                NetSales: net,
                AverageOrder: orders == 0 ? 0 : Math.Round((menuSales - discount) / orders, 0, MidpointRounding.AwayFromZero),
                DeliveryFee: deliveryFee,
                ServiceFee: serviceFee,
                Tax: tax,
                TotalReceived: net + deliveryFee + serviceFee + tax,
                Cost: cost,
                GrossProfit: net - cost);
        }
    }

    // ==========================================
    // Lembar Excel
    // ==========================================

    private static string FulfillmentLabel(string? code) => code switch
    {
        null => "Semua",
        FulfillmentTypes.Delivery => "Pesan Antar",
        _ => "Ambil Sendiri"
    };

    private static XlsxSheet SummarySheet(SalesReportDto report, string? fulfillment)
    {
        var sheet = new XlsxSheet("Ringkasan",
        [
            new("Keterangan", Width: 34),
            new("Periode ini", XlsxType.Number, 26),
            new("Periode sebelumnya", XlsxType.Number, 26)
        ]);
        var (now, before) = (report.Current, report.Previous);
        sheet.AddRow("Periode", $"{report.DateFrom:dd/MM/yyyy} - {report.DateTo:dd/MM/yyyy}",
            $"{report.PreviousFrom:dd/MM/yyyy} - {report.PreviousTo:dd/MM/yyyy}");
        sheet.AddRow("Cara terima", FulfillmentLabel(fulfillment), FulfillmentLabel(fulfillment));
        sheet.AddRow("Pesanan lunas", now.Orders, before.Orders);
        sheet.AddRow("Porsi terjual (tanggal kirim)", now.Portions, before.Portions);
        sheet.AddRow("Rata-rata per pesanan (Rp)", now.AverageOrder, before.AverageOrder);
        sheet.AddRow("Harga menu (Rp)", now.MenuSales, before.MenuSales);
        sheet.AddRow("Potongan voucher (Rp)", -now.Discount, -before.Discount);
        sheet.AddRow("Refund (Rp)", -now.Refund, -before.Refund);
        sheet.AddRow("Penjualan bersih (Rp)", now.NetSales, before.NetSales);
        sheet.AddRow("Ongkir (Rp)", now.DeliveryFee, before.DeliveryFee);
        sheet.AddRow("Biaya layanan (Rp)", now.ServiceFee, before.ServiceFee);
        sheet.AddRow("Pajak (Rp)", now.Tax, before.Tax);
        sheet.AddRow("Total diterima (Rp)", now.TotalReceived, before.TotalReceived);
        if (now.GrossProfit != null)
        {
            sheet.AddRow("HPP menu (Rp)", -now.Cost, -before.Cost);
            sheet.AddRow("Laba kotor (Rp)", now.GrossProfit, before.GrossProfit);
            sheet.AddRow("Margin laba kotor (%)", MarginPercent(now), MarginPercent(before));
            sheet.AddRow("Porsi tanpa HPP", report.PortionsWithoutCost, null);
        }
        return sheet;
    }

    private static decimal? MarginPercent(SalesTotalsDto totals) =>
        totals.NetSales <= 0 ? null : Math.Round((totals.GrossProfit ?? 0) / totals.NetSales * 100, 0, MidpointRounding.AwayFromZero);

    private static XlsxSheet DailySheet(SalesReportDto report, bool includeProfit)
    {
        List<XlsxColumn> columns =
        [
            new("Tanggal", XlsxType.Date, 15),
            new("Pesanan lunas", XlsxType.Number, 14, Sum: true),
            new("Porsi (tanggal kirim)", XlsxType.Number, 20, Sum: true),
            new("Harga menu (Rp)", XlsxType.Number, 18, Sum: true),
            new("Voucher (Rp)", XlsxType.Number, 16, Sum: true),
            new("Refund (Rp)", XlsxType.Number, 16, Sum: true),
            new("Penjualan bersih (Rp)", XlsxType.Number, 22, Sum: true)
        ];
        if (includeProfit) columns.Add(new("Laba kotor (Rp)", XlsxType.Number, 18, Sum: true));

        var sheet = new XlsxSheet("Per hari", columns);
        foreach (var d in report.Daily)
        {
            List<object?> row = [d.Date, d.Orders, d.Portions, d.MenuSales, d.Discount, d.Refund, d.NetSales];
            if (includeProfit) row.Add(d.GrossProfit);
            sheet.AddRow([.. row]);
        }
        return sheet;
    }

    private static XlsxSheet MenuSheet(SalesReportDto report, bool includeProfit)
    {
        List<XlsxColumn> columns =
        [
            new("Menu", Width: 36),
            new("Kategori", Width: 20),
            new("Porsi", XlsxType.Number, 10, Sum: true),
            new("Harga menu (Rp)", XlsxType.Number, 18, Sum: true),
            new("Menu aktif", Width: 12)
        ];
        if (includeProfit) columns.Add(new("Laba sebelum voucher (Rp)", XlsxType.Number, 26, Sum: true));

        var sheet = new XlsxSheet("Per menu", columns);
        foreach (var m in report.Menus)
        {
            List<object?> row = [m.MenuName, m.CategoryName, m.Portions, m.Sales, m.IsActive ? "Ya" : "Tidak"];
            if (includeProfit) row.Add(m.GrossProfit is { } profit ? profit : m.Portions > 0 ? "HPP belum diisi" : null);
            sheet.AddRow([.. row]);
        }
        return sheet;
    }

    private static XlsxSheet TransactionSheet(IReadOnlyList<SalesTransactionRow> rows, TimeZoneInfo tz)
    {
        var sheet = new XlsxSheet("Transaksi",
        [
            new("Dibayar pada", XlsxType.DateTime, 18),
            new("No. pesanan", Width: 24),
            new("Pelanggan", Width: 24),
            new("Cara terima", Width: 14),
            new("Voucher", Width: 14),
            new("Harga menu (Rp)", XlsxType.Number, 18, Sum: true),
            new("Potongan voucher (Rp)", XlsxType.Number, 22, Sum: true),
            new("Ongkir (Rp)", XlsxType.Number, 14, Sum: true),
            new("Biaya layanan (Rp)", XlsxType.Number, 18, Sum: true),
            new("Pajak (Rp)", XlsxType.Number, 14, Sum: true),
            new("Total dibayar (Rp)", XlsxType.Number, 18, Sum: true)
        ]);
        foreach (var r in rows)
        {
            sheet.AddRow(ToLocal(r.PaidAt, tz), r.OrderNumber, r.CustomerName, FulfillmentLabel(r.FulfillmentType), r.VoucherCode,
                r.Subtotal, r.DiscountAmount, r.DeliveryFee, r.ServiceFee, r.TaxAmount, r.GrandTotal);
        }
        return sheet;
    }

    private static XlsxSheet RefundSheet(IReadOnlyList<SalesRefundRow> rows, TimeZoneInfo tz)
    {
        var sheet = new XlsxSheet("Refund",
        [
            new("Direfund pada", XlsxType.DateTime, 18),
            new("No. pesanan", Width: 24),
            new("Pelanggan", Width: 24),
            new("Tanggal kirim", XlsxType.Date, 14),
            new("Nominal (Rp)", XlsxType.Number, 16, Sum: true),
            new("Keterangan nominal", Width: 20),
            new("Catatan", Width: 36)
        ]);
        foreach (var r in rows)
        {
            sheet.AddRow(ToLocal(r.RefundedAt, tz), r.OrderNumber, r.CustomerName, OrderMapper.ToDateOnly(r.DeliveryDate),
                r.Amount, r.IsEstimated ? "Perkiraan" : "Tercatat", r.Note);
        }
        return sheet;
    }
}
