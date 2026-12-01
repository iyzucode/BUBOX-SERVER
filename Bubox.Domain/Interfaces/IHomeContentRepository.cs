using Bubox.Domain.Entities;

namespace Bubox.Domain.Interfaces;

public interface IHomeContentRepository
{
    /// <summary>Semua konten (admin) atau hanya yang aktif (beranda), urut section lalu sort_order. Tanpa isi gambar.</summary>
    Task<IEnumerable<HomeContent>> GetListAsync(bool activeOnly);

    Task<HomeContent?> GetByIdAsync(Guid id);

    Task<HomeContentImage?> GetImageAsync(Guid id);

    /// <summary>sort_order untuk konten baru di section ini (paling belakang).</summary>
    Task<int> GetNextSortOrderAsync(string section);

    /// <summary>Gambar null hanya untuk ABOUT (teks saja).</summary>
    Task CreateAsync(HomeContent content, HomeContentImage? image);

    /// <summary>Ubah teks; gambar ikut diganti bila <paramref name="image"/> tidak null.</summary>
    Task UpdateAsync(HomeContent content, HomeContentImage? image);

    Task SetActiveAsync(Guid id, bool isActive, Guid updatedBy);

    /// <summary>Tetapkan urutan baru konten satu section (indeks daftar = sort_order).</summary>
    Task ReorderAsync(string section, IReadOnlyList<Guid> orderedIds, Guid updatedBy);

    Task<bool> DeleteAsync(Guid id);
}
