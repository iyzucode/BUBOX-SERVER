using System.Text.Json;
using Bubox.Application.DTOs.Order;
using Bubox.Application.Exceptions;
using Bubox.Application.Interfaces;
using Bubox.Application.Services.Export;
using Bubox.Domain.Interfaces;

namespace Bubox.Application.Services;

/// <summary>
/// Tutup buku: menyimpan Laporan Penjualan satu periode secara permanen. Periode selalu bersambung (mulai sehari
/// setelah tutup buku terakhir) dan paling akhir sampai kemarin. Perubahan pada periode yang sudah ditutup dicatat
/// sebagai penyesuaian di tutup buku berikutnya, sehingga jumlah semua tutup buku tetap sama dengan data sebenarnya.
/// </summary>
public class BookClosingService(
    IBookClosingRepository repository,
    ISalesReportRepository salesRepository,
    SalesReportCalculator calculator,
    ISettingsService settingsService,
    IUserRepository userRepository) : IBookClosingService
{
    private const int MaxTextLength = 300;
    private static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;

    public async Task<BookClosingPreviewDto> GetPreviewAsync(DateOnly? dateTo)
    {
        var next = await GetNextAsync();
        if (next.UnavailableReason != null)
        {
            return new BookClosingPreviewDto(next.UnavailableReason, null);
        }

        var monthEnd = new DateOnly(next.From.Year, next.From.Month, 1).AddMonths(1).AddDays(-1);
        var draft = await BuildDraftAsync(next, dateTo ?? (monthEnd < next.MaxTo ? monthEnd : next.MaxTo));
        return new BookClosingPreviewDto(null, draft);
    }

    public async Task<Guid> CloseAsync(CloseBookRequest request, Guid userId)
    {
        var note = CleanText(request.Note, "Catatan");
        var next = await GetNextAsync();
        if (next.UnavailableReason != null)
        {
            throw new InvalidBookClosingException(next.UnavailableReason);
        }
        if (request.DateFrom != next.From)
        {
            throw Changed();
        }

        var draft = await BuildDraftAsync(next, request.DateTo);
        if (draft.MenusWithoutCost.Count > 0)
        {
            throw new InvalidBookClosingException($"Isi HPP dulu untuk: {string.Join(", ", draft.MenusWithoutCost)}.");
        }
        if (draft.Totals.Result.NetSales != request.ExpectedNetSales || draft.Totals.Result.GrossProfit != request.ExpectedGrossProfit)
        {
            throw Changed();
        }

        var range = next.Period(draft.DateTo).ToRange();
        var snapshot = new BookClosingSnapshot(
            draft.Report,
            await salesRepository.GetTransactionsAsync(range),
            await salesRepository.GetRefundsAsync(range),
            next.TimeZoneId);

        var row = new BookClosingRow
        {
            Id = Guid.NewGuid(),
            DateFrom = draft.DateFrom.ToDateTime(TimeOnly.MinValue),
            DateTo = draft.DateTo.ToDateTime(TimeOnly.MinValue),
            ResultJson = JsonSerializer.Serialize(draft.Totals, Json),
            DetailJson = JsonSerializer.Serialize(snapshot, Json),
            Note = note,
            ClosedAt = DateTime.UtcNow,
            ClosedBy = userId,
            ClosedByName = await GetUserNameAsync(userId)
        };
        if (!await repository.TryInsertAsync(row, next.PreviousId))
        {
            throw Changed();
        }
        return row.Id;
    }

    public async Task ReopenAsync(ReopenBookRequest request, Guid userId)
    {
        var reason = CleanText(request.Reason, "Alasan");
        if (reason is not { Length: >= 3 })
        {
            throw new InvalidBookClosingException("Alasan pembatalan wajib diisi, minimal 3 karakter.");
        }
        if (await repository.GetByIdAsync(request.Id) is null)
        {
            throw new BookClosingNotFoundException();
        }
        if (!await repository.TryReopenAsync(request.Id, userId, await GetUserNameAsync(userId), reason, DateTime.UtcNow))
        {
            throw new BookClosingConflictException("Hanya tutup buku terakhir yang masih berlaku yang bisa dibatalkan.");
        }
    }

    public async Task<IReadOnlyList<BookClosingDto>> GetAllAsync()
    {
        var rows = await repository.GetAllAsync();
        var latestId = LatestActive(rows)?.Id;
        return rows.Select(r => ToDto(r, latestId)).ToList();
    }

    public async Task<BookClosingDetailDto> GetByIdAsync(Guid id)
    {
        var (closing, snapshot) = await LoadAsync(id);
        return new BookClosingDetailDto(closing, snapshot.Report);
    }

    public async Task<AdminExportFile> ExportAsync(Guid id)
    {
        var (closing, snapshot) = await LoadAsync(id);
        var tz = TimeZoneInfo.FindSystemTimeZoneById(snapshot.TimeZoneId);
        var file = XlsxWriter.Build(
        [
            SalesReportSheets.Closing(closing, tz),
            SalesReportSheets.Daily(snapshot.Report, includeProfit: true),
            SalesReportSheets.Menus(snapshot.Report, includeProfit: true),
            SalesReportSheets.Transactions(snapshot.Transactions, tz),
            SalesReportSheets.Refunds(snapshot.Refunds, tz)
        ]);
        return new AdminExportFile(file, $"tutup-buku_{closing.DateFrom:yyyy-MM-dd}_{closing.DateTo:yyyy-MM-dd}.xlsx");
    }

    // ==========================================
    // Perhitungan
    // ==========================================

    private sealed record NextPeriod(
        string? UnavailableReason, DateOnly From, DateOnly MaxTo, TimeZoneInfo TimeZone, string TimeZoneId,
        Guid? PreviousId, IReadOnlyList<BookClosingRow> Closed)
    {
        public SalesPeriod Period(DateOnly to) => new(From, to, null, TimeZone, TimeZoneId);
    }

    private async Task<NextPeriod> GetNextAsync()
    {
        var settings = await settingsService.GetEffectiveOrderSettingsAsync();
        var yesterday = settings.GetLocalToday(DateTime.UtcNow).AddDays(-1);
        var closed = (await repository.GetAllAsync()).Where(r => r.ReopenedAt == null).ToList();
        var latest = LatestActive(closed);

        DateOnly from;
        if (latest != null)
        {
            from = OrderMapper.ToDateOnly(latest.DateTo).AddDays(1);
        }
        else if (await repository.GetFirstSaleDateAsync(settings.TimeZoneId) is { } firstSale)
        {
            from = new DateOnly(firstSale.Year, firstSale.Month, 1);
        }
        else
        {
            return Unavailable("Belum ada penjualan yang bisa ditutup.");
        }
        if (from > yesterday)
        {
            return Unavailable(latest != null
                ? "Semua hari sampai kemarin sudah ditutup. Periode berikutnya bisa ditutup mulai besok."
                : "Buku bisa ditutup mulai besok, karena hari ini masih bisa menerima pesanan.");
        }

        var longest = from.AddDays(SalesReportCalculator.MaxRangeDays - 1);
        return new NextPeriod(null, from, longest < yesterday ? longest : yesterday, settings.TimeZone, settings.TimeZoneId, latest?.Id, closed);

        NextPeriod Unavailable(string reason) =>
            new(reason, default, default, settings.TimeZone, settings.TimeZoneId, latest?.Id, closed);
    }

    private async Task<BookClosingDraftDto> BuildDraftAsync(NextPeriod next, DateOnly dateTo)
    {
        if (dateTo < next.From || dateTo > next.MaxTo)
        {
            throw new InvalidBookClosingException($"Tanggal akhir harus antara {next.From:dd/MM/yyyy} dan {next.MaxTo:dd/MM/yyyy}.");
        }

        var period = next.Period(dateTo);
        var reportTask = calculator.BuildAsync(period, includeProfit: true);
        var adjustmentTask = GetAdjustmentAsync(next);
        var missingTask = repository.GetMenusWithoutCostAsync(period.ToRange());
        var reviewTask = repository.CountPaymentsToReviewAsync();
        await Task.WhenAll(reportTask, adjustmentTask, missingTask, reviewTask);

        var report = await reportTask;
        var adjustment = await adjustmentTask;
        return new BookClosingDraftDto(
            next.From, dateTo, next.MaxTo,
            new BookClosingTotalsDto(report.Current, adjustment, adjustment == null ? report.Current : report.Current.Plus(adjustment)),
            report,
            await missingTask,
            await reviewTask);
    }

    /// <summary>Angka sebenarnya sekarang untuk semua periode yang sudah ditutup, dikurangi yang sudah dibukukan.</summary>
    private async Task<SalesTotalsDto?> GetAdjustmentAsync(NextPeriod next)
    {
        if (next.Closed.Count == 0) return null;

        var first = OrderMapper.ToDateOnly(next.Closed.Min(c => c.DateFrom));
        var actual = await calculator.GetTotalsAsync(new SalesPeriod(first, next.From.AddDays(-1), null, next.TimeZone, next.TimeZoneId));
        var booked = next.Closed.Select(c => ReadTotals(c).Result).Aggregate((a, b) => a.Plus(b));
        var difference = actual.Minus(booked);
        return difference.IsZero ? null : difference;
    }

    // ==========================================
    // Bantuan
    // ==========================================

    private static BookClosingRow? LatestActive(IEnumerable<BookClosingRow> rows) =>
        rows.Where(r => r.ReopenedAt == null).MaxBy(r => r.DateTo);

    private static BookClosingTotalsDto ReadTotals(BookClosingRow row) =>
        JsonSerializer.Deserialize<BookClosingTotalsDto>(row.ResultJson, Json)!;

    private async Task<(BookClosingDto Closing, BookClosingSnapshot Snapshot)> LoadAsync(Guid id)
    {
        var row = await repository.GetByIdAsync(id) ?? throw new BookClosingNotFoundException();
        var latestId = LatestActive(await repository.GetAllAsync())?.Id;
        return (ToDto(row, latestId), JsonSerializer.Deserialize<BookClosingSnapshot>(row.DetailJson!, Json)!);
    }

    private static BookClosingDto ToDto(BookClosingRow r, Guid? latestId) => new(
        r.Id, OrderMapper.ToDateOnly(r.DateFrom), OrderMapper.ToDateOnly(r.DateTo), ReadTotals(r), r.Note, r.ClosedAt, r.ClosedByName,
        r.ReopenedAt, r.ReopenedByName, r.ReopenReason, CanReopen: r.Id == latestId);

    private async Task<string> GetUserNameAsync(Guid userId)
    {
        var user = await userRepository.GetByIdAsync(userId) ?? throw new UnauthorizedAccessException("Sesi pengguna tidak valid.");
        return string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName;
    }

    private static string? CleanText(string? text, string label)
    {
        var clean = text?.Trim();
        if (string.IsNullOrEmpty(clean)) return null;
        return clean.Length <= MaxTextLength
            ? clean
            : throw new InvalidBookClosingException($"{label} maksimal {MaxTextLength} karakter.");
    }

    private static BookClosingConflictException Changed() =>
        new("Angkanya berubah sejak pratinjau dibuka. Periksa lagi angka terbaru sebelum menutup buku.");
}
