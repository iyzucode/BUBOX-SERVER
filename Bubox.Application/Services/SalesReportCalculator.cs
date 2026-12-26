using Bubox.Application.DTOs.Order;
using Bubox.Domain.Interfaces;

namespace Bubox.Application.Services;

/// <summary>Rentang tanggal lokal (inklusif) yang dihitung. Fulfillment null = semua cara terima.</summary>
public sealed record SalesPeriod(DateOnly From, DateOnly To, string? Fulfillment, TimeZoneInfo TimeZone, string TimeZoneId)
{
    public int Days => To.DayNumber - From.DayNumber + 1;
    public DateOnly PreviousFrom => From.AddDays(-Days);
    public DateOnly PreviousTo => From.AddDays(-1);

    public SalesReportRange ToRange() => new(
        LocalMidnightUtc(From),
        LocalMidnightUtc(To.AddDays(1)),
        From.ToDateTime(TimeOnly.MinValue),
        To.ToDateTime(TimeOnly.MinValue),
        TimeZoneId,
        Fulfillment);

    private DateTime LocalMidnightUtc(DateOnly date) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), TimeZone);

    public static DateTime ToLocal(DateTime utc, TimeZoneInfo tz) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz);
}

/// <summary>
/// Perhitungan bersama Laporan Penjualan & Tutup Buku: uang masuk dihitung menurut tanggal bayar, refund menurut
/// tanggal refund dilakukan, porsi & menu terlaris menurut tanggal kirim.
/// Ongkir, biaya layanan, dan pajak dipisahkan dari penjualan bersih. Laba kotor = penjualan bersih − HPP,
/// keduanya menurut tanggal bayar.
/// </summary>
public class SalesReportCalculator(ISalesReportRepository repository)
{
    public const int MaxRangeDays = 366;

    public async Task<SalesReportDto> BuildAsync(SalesPeriod period, bool includeProfit)
    {
        // Periode ini & pembandingnya berurutan, jadi cukup sekali ambil
        var ledgerTask = LoadAsync(period with { From = period.PreviousFrom }, includeProfit);
        var menuTask = repository.GetMenuSalesAsync(period.ToRange());
        var pendingTask = repository.GetPendingRefundsAsync(period.Fulfillment);
        await Task.WhenAll(ledgerTask, menuTask, pendingTask);
        var ledger = await ledgerTask;

        var daily = Enumerable.Range(0, period.Days)
            .Select(i => period.From.AddDays(i))
            .Select(date =>
            {
                var row = ledger.Sales.GetValueOrDefault(date);
                var refund = ledger.RefundByDate.GetValueOrDefault(date);
                var menuSales = row?.MenuSales ?? 0;
                var discount = row?.Discount ?? 0;
                var net = menuSales - discount - refund;
                return new SalesDailyDto(date, row?.Orders ?? 0, ledger.Portions.GetValueOrDefault(date), menuSales, discount, refund,
                    net, includeProfit ? net - (ledger.Costs.GetValueOrDefault(date)?.Cost ?? 0) : null);
            })
            .ToList();

        var pending = await pendingTask;
        return new SalesReportDto(
            DateFrom: period.From,
            DateTo: period.To,
            PreviousFrom: period.PreviousFrom,
            PreviousTo: period.PreviousTo,
            Current: ledger.Totals(period.From, period.To),
            Previous: ledger.Totals(period.PreviousFrom, period.PreviousTo),
            Daily: daily,
            Menus: (await menuTask)
                .Select(m => new SalesMenuDto(m.MenuId, m.MenuName, m.CategoryName, m.Portions, m.Sales, m.IsActive,
                    includeProfit ? m.Sales - m.Cost : null))
                .ToList(),
            PendingRefundDays: pending.Days,
            PendingRefundAmount: pending.Amount,
            EstimatedRefunds: ledger.Refunds.Count(r => r.Date >= period.From && r.Row.IsEstimated),
            PortionsWithoutCost: includeProfit
                ? ledger.Costs.Where(c => c.Key >= period.From).Sum(c => c.Value.PortionsWithoutCost)
                : null);
    }

    /// <summary>Hanya angka total, termasuk HPP & laba; rentangnya boleh lebih dari setahun.</summary>
    public async Task<SalesTotalsDto> GetTotalsAsync(SalesPeriod period) =>
        (await LoadAsync(period, includeProfit: true)).Totals(period.From, period.To);

    private async Task<Ledger> LoadAsync(SalesPeriod period, bool includeProfit)
    {
        var range = period.ToRange();
        var salesTask = repository.GetDailySalesAsync(range);
        var portionTask = repository.GetDailyPortionsAsync(range);
        var costTask = includeProfit
            ? repository.GetDailyCostsAsync(range)
            : Task.FromResult<IReadOnlyList<SalesCostRow>>([]);
        var refundTask = repository.GetRefundsAsync(range);
        await Task.WhenAll(salesTask, portionTask, costTask, refundTask);

        var refunds = (await refundTask)
            .Select(r => (DateOnly.FromDateTime(SalesPeriod.ToLocal(r.RefundedAt, period.TimeZone)), r))
            .ToList();
        return new Ledger(
            (await salesTask).ToDictionary(r => OrderMapper.ToDateOnly(r.Date)),
            (await portionTask).ToDictionary(r => OrderMapper.ToDateOnly(r.Date), r => r.Portions),
            (await costTask).ToDictionary(r => OrderMapper.ToDateOnly(r.Date)),
            refunds,
            includeProfit);
    }

    /// <summary>Angka per tanggal dari satu kali ambil data.</summary>
    private sealed class Ledger(
        Dictionary<DateOnly, SalesDayRow> sales,
        Dictionary<DateOnly, int> portions,
        Dictionary<DateOnly, SalesCostRow> costs,
        List<(DateOnly Date, SalesRefundRow Row)> refunds,
        bool includeProfit)
    {
        public Dictionary<DateOnly, SalesDayRow> Sales => sales;
        public Dictionary<DateOnly, int> Portions => portions;
        public Dictionary<DateOnly, SalesCostRow> Costs => costs;
        public List<(DateOnly Date, SalesRefundRow Row)> Refunds => refunds;
        public Dictionary<DateOnly, decimal> RefundByDate { get; } =
            refunds.GroupBy(r => r.Date).ToDictionary(g => g.Key, g => g.Sum(r => r.Row.Amount));

        public SalesTotalsDto Totals(DateOnly from, DateOnly to)
        {
            var rows = sales.Where(s => s.Key >= from && s.Key <= to).Select(s => s.Value).ToList();
            return SalesTotalsDto.Create(
                orders: rows.Sum(r => r.Orders),
                portions: portions.Where(p => p.Key >= from && p.Key <= to).Sum(p => p.Value),
                menuSales: rows.Sum(r => r.MenuSales),
                discount: rows.Sum(r => r.Discount),
                refund: RefundByDate.Where(r => r.Key >= from && r.Key <= to).Sum(r => r.Value),
                deliveryFee: rows.Sum(r => r.DeliveryFee),
                serviceFee: rows.Sum(r => r.ServiceFee),
                tax: rows.Sum(r => r.Tax),
                cost: includeProfit ? costs.Where(c => c.Key >= from && c.Key <= to).Sum(c => c.Value.Cost) : null);
        }
    }
}
