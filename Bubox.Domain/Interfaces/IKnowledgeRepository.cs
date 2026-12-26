using Bubox.Domain.Entities;

namespace Bubox.Domain.Interfaces;

public interface IKnowledgeRepository
{
    /// <summary>Semua materi (admin) atau hanya yang aktif, urut tampil. Tanpa isi PDF.</summary>
    Task<IReadOnlyList<Knowledge>> GetListAsync(bool activeOnly);
    Task<Knowledge?> GetByIdAsync(Guid id);
    Task<KnowledgeDocument?> GetDocumentAsync(Guid id);

    /// <summary>Materi baru tampil paling belakang.</summary>
    Task<Guid> CreateAsync(string title, KnowledgeFile file, Guid adminId);
    /// <summary>PDF ikut diganti bila <paramref name="file"/> tidak null. False bila materi tidak ada.</summary>
    Task<bool> UpdateAsync(Guid id, string title, KnowledgeFile? file, Guid adminId);
    Task<bool> SetActiveAsync(Guid id, bool isActive, Guid adminId);
    /// <summary>Indeks daftar = urutan tampil.</summary>
    Task ReorderAsync(IReadOnlyList<Guid> orderedIds, Guid adminId);
    Task<bool> DeleteAsync(Guid id);
}
