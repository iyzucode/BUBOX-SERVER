using Bubox.Application.DTOs.HomeContent;

namespace Bubox.Application.Interfaces;

public interface IHomeContentService
{
    /// <summary>Konten aktif untuk beranda (tanpa login).</summary>
    Task<HomePublishedContentDto> GetPublishedAsync();

    Task<HomeContentImageResult?> GetImageAsync(Guid id);

    /// <summary>Semua konten (aktif & nonaktif) untuk admin.</summary>
    Task<IReadOnlyList<HomeContentDto>> GetAllAsync();

    Task<HomeContentDto> CreateAsync(UpsertHomeContentRequest request, byte[]? image, Guid adminId);

    /// <summary>Ubah teks; gambar diganti bila <paramref name="image"/> diisi.</summary>
    Task<HomeContentDto> UpdateAsync(Guid id, UpsertHomeContentRequest request, byte[]? image, Guid adminId);

    Task<HomeContentDto> SetActiveAsync(Guid id, bool isActive, Guid adminId);

    Task<IReadOnlyList<HomeContentDto>> ReorderAsync(ReorderHomeContentRequest request, Guid adminId);

    Task DeleteAsync(Guid id);
}
