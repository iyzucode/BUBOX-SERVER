using Bubox.Application.DTOs.Knowledge;
using Bubox.Domain.Entities;

namespace Bubox.Application.Interfaces;

public interface IKnowledgeService
{
    Task<IReadOnlyList<KnowledgeDto>> GetPublishedAsync();
    /// <summary>PDF satu materi. Materi yang disembunyikan hanya bisa dibuka bila <paramref name="includeHidden"/>.</summary>
    Task<KnowledgeDocument> GetDocumentAsync(Guid id, bool includeHidden);

    Task<IReadOnlyList<AdminKnowledgeDto>> GetAllAsync();
    Task<AdminKnowledgeDto> CreateAsync(string? title, KnowledgeUpload? file, Guid adminId);
    /// <summary>Tanpa file = PDF tetap.</summary>
    Task<AdminKnowledgeDto> UpdateAsync(Guid id, string? title, KnowledgeUpload? file, Guid adminId);
    Task SetActiveAsync(Guid id, bool isActive, Guid adminId);
    Task ReorderAsync(ReorderKnowledgeRequest request, Guid adminId);
    Task DeleteAsync(Guid id);
}
