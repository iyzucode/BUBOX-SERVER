using Bubox.Domain.Interfaces;

namespace Bubox.Application.DTOs.Order;

/// <summary>
/// Angka tutup buku. Adjustment = perubahan pada periode yang sudah ditutup sebelumnya (mis. hari kirim yang baru
/// dibatalkan), null bila tidak ada. Result = Period + Adjustment.
/// </summary>
public record BookClosingTotalsDto(SalesTotalsDto Period, SalesTotalsDto? Adjustment, SalesTotalsDto Result);

/// <summary>Isi kolom book_closings.detail.</summary>
public record BookClosingSnapshot(
    SalesReportDto Report,
    IReadOnlyList<SalesTransactionRow> Transactions,
    IReadOnlyList<SalesRefundRow> Refunds,
    string TimeZoneId
);

/// <summary>Periode berikutnya yang bisa ditutup. DateFrom ditentukan sistem: sehari setelah tutup buku terakhir.</summary>
public record BookClosingPreviewDto(
    /// <summary>Terisi = belum ada yang bisa ditutup; Draft null.</summary>
    string? UnavailableReason,
    BookClosingDraftDto? Draft
);

public record BookClosingDraftDto(
    DateOnly DateFrom,
    DateOnly DateTo,
    /// <summary>Tanggal akhir paling lambat (kemarin).</summary>
    DateOnly MaxDateTo,
    BookClosingTotalsDto Totals,
    SalesReportDto Report,
    /// <summary>Harus kosong sebelum buku bisa ditutup.</summary>
    IReadOnlyList<string> MenusWithoutCost,
    /// <summary>Uang masuk yang masih perlu ditinjau (semua periode); tidak terhitung sebagai penjualan.</summary>
    int PaymentsToReview
);

/// <summary>ExpectedGrossProfit & ExpectedNetSales = angka yang dilihat pengguna di pratinjau.</summary>
public record CloseBookRequest(
    DateOnly DateFrom,
    DateOnly DateTo,
    decimal ExpectedNetSales,
    decimal ExpectedGrossProfit,
    string? Note = null
);

public record ReopenBookRequest(Guid Id, string Reason);

public record BookClosingDto(
    Guid Id,
    DateOnly DateFrom,
    DateOnly DateTo,
    BookClosingTotalsDto Totals,
    string? Note,
    DateTime ClosedAt,
    string ClosedByName,
    /// <summary>Terisi = dibatalkan; hanya riwayat.</summary>
    DateTime? ReopenedAt,
    string? ReopenedByName,
    string? ReopenReason,
    /// <summary>Hanya tutup buku terakhir yang bisa dibatalkan.</summary>
    bool CanReopen
);

public record BookClosingDetailDto(BookClosingDto Closing, SalesReportDto Report);
