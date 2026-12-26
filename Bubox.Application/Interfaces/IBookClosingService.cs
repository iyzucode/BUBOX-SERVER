using Bubox.Application.DTOs.Order;
using Bubox.Application.Services;

namespace Bubox.Application.Interfaces;

public interface IBookClosingService
{
    /// <summary>dateTo kosong = akhir bulan dari tanggal awal periode, paling lambat kemarin.</summary>
    Task<BookClosingPreviewDto> GetPreviewAsync(DateOnly? dateTo);
    Task<Guid> CloseAsync(CloseBookRequest request, Guid userId);
    Task ReopenAsync(ReopenBookRequest request, Guid userId);
    Task<IReadOnlyList<BookClosingDto>> GetAllAsync();
    Task<BookClosingDetailDto> GetByIdAsync(Guid id);
    Task<AdminExportFile> ExportAsync(Guid id);
}
