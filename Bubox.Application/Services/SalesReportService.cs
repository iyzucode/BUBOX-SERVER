using Bubox.Application.DTOs.Order;
using Bubox.Application.Exceptions;
using Bubox.Application.Interfaces;
using Bubox.Application.Services.Export;
using Bubox.Domain.Constants;
using Bubox.Domain.Interfaces;

namespace Bubox.Application.Services;

/// <summary>Laporan Penjualan: selalu dari data terbaru. Aturan hitungnya ada di <see cref="SalesReportCalculator"/>.</summary>
public class SalesReportService(
    ISalesReportRepository repository,
    SalesReportCalculator calculator,
    ISettingsService settingsService) : ISalesReportService
{
    private const int MaxRangeDays = SalesReportCalculator.MaxRangeDays;
    private const int DefaultRangeDays = 30;

    public async Task<SalesReportDto> GetReportAsync(SalesReportRequest request, bool includeProfit) =>
        await calculator.BuildAsync(await ParseAsync(request), includeProfit);

    public async Task<AdminExportFile> ExportAsync(SalesReportRequest request, bool includeProfit)
    {
        var period = await ParseAsync(request);
        var report = await calculator.BuildAsync(period, includeProfit);
        var range = period.ToRange();
        var transactions = await repository.GetTransactionsAsync(range);
        var refunds = await repository.GetRefundsAsync(range);

        var file = XlsxWriter.Build(
        [
            SalesReportSheets.Summary(report, period.Fulfillment),
            SalesReportSheets.Daily(report, includeProfit),
            SalesReportSheets.Menus(report, includeProfit),
            SalesReportSheets.Transactions(transactions, period.TimeZone),
            SalesReportSheets.Refunds(refunds, period.TimeZone)
        ]);
        return new AdminExportFile(file, $"laporan-penjualan_{period.From:yyyy-MM-dd}_{period.To:yyyy-MM-dd}.xlsx");
    }

    private async Task<SalesPeriod> ParseAsync(SalesReportRequest request)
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

        return new SalesPeriod(from, to, fulfillment, settings.TimeZone, settings.TimeZoneId);
    }
}
