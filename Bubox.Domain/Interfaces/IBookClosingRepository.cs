namespace Bubox.Domain.Interfaces;

/// <summary>Satu tutup buku. ResultJson & DetailJson = salinan angka saat ditutup.</summary>
public class BookClosingRow
{
    public Guid Id { get; set; }
    public DateTime DateFrom { get; set; }
    public DateTime DateTo { get; set; }
    public string ResultJson { get; set; } = string.Empty;
    /// <summary>Hanya terisi dari GetByIdAsync.</summary>
    public string? DetailJson { get; set; }
    public string? Note { get; set; }
    public DateTime ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public string ClosedByName { get; set; } = string.Empty;
    /// <summary>Terisi = tutup buku ini sudah dibatalkan.</summary>
    public DateTime? ReopenedAt { get; set; }
    public string? ReopenedByName { get; set; }
    public string? ReopenReason { get; set; }
}

public interface IBookClosingRepository
{
    /// <summary>Semua tutup buku termasuk yang dibatalkan, periode terbaru dulu.</summary>
    Task<IReadOnlyList<BookClosingRow>> GetAllAsync();
    Task<BookClosingRow?> GetByIdAsync(Guid id);

    /// <summary>Tanggal lokal pembayaran pertama; null bila belum ada penjualan.</summary>
    Task<DateTime?> GetFirstSaleDateAsync(string timeZoneId);
    /// <summary>Menu dengan porsi terjual (menurut tanggal bayar) yang HPP-nya belum diisi.</summary>
    Task<IReadOnlyList<string>> GetMenusWithoutCostAsync(SalesReportRange range);
    Task<int> CountPaymentsToReviewAsync();

    /// <summary>False bila tutup buku terakhir yang berlaku bukan lagi <paramref name="previousId"/>.</summary>
    Task<bool> TryInsertAsync(BookClosingRow row, Guid? previousId);
    /// <summary>False bila sudah dibatalkan atau bukan tutup buku terakhir.</summary>
    Task<bool> TryReopenAsync(Guid id, Guid userId, string userName, string reason, DateTime nowUtc);
}
