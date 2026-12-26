namespace Bubox.Application.DTOs.Knowledge;

/// <summary>Satu materi untuk pelanggan. FileUrl berversi (?v=…).</summary>
public record KnowledgeDto(Guid Id, string Title, int FileSize, string FileUrl);

public record AdminKnowledgeDto(Guid Id, string Title, string FileName, int FileSize, bool IsActive);

/// <summary>PDF yang diunggah admin.</summary>
public record KnowledgeUpload(string FileName, byte[] Data);

public record SetKnowledgeActiveRequest(bool IsActive);

public record ReorderKnowledgeRequest(List<Guid> Ids);
