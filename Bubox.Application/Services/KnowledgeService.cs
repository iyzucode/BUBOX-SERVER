using Bubox.Application.DTOs.Knowledge;
using Bubox.Application.Exceptions;
using Bubox.Application.Interfaces;
using Bubox.Domain.Entities;
using Bubox.Domain.Interfaces;

namespace Bubox.Application.Services;

/// <summary>Materi Pengetahuan (judul + PDF) di menu Profil, diatur admin.</summary>
public class KnowledgeService(IKnowledgeRepository repository) : IKnowledgeService
{
    /// <summary>Batas body di KnowledgeController dan Caddyfile sedikit di atas angka ini.</summary>
    public const int MaxFileBytes = 10 * 1024 * 1024;

    private const int TitleMin = 3;
    private const int TitleMax = 100;
    private const int FileNameMax = 150;
    /// <summary>Penanda PDF boleh didahului sedikit data lain, tetapi harus ada di 1024 byte pertama.</summary>
    private const int SignatureWindow = 1024;

    public async Task<IReadOnlyList<KnowledgeDto>> GetPublishedAsync() =>
        (await repository.GetListAsync(activeOnly: true))
            .Select(k => new KnowledgeDto(k.Id, k.Title, k.FileSize,
                $"/api/Knowledge/File/{k.Id}?v={new DateTimeOffset(k.FileUpdatedAt).ToUnixTimeMilliseconds()}"))
            .ToList();

    public async Task<KnowledgeDocument> GetDocumentAsync(Guid id, bool includeHidden)
    {
        var document = await repository.GetDocumentAsync(id);
        return document is not null && (document.IsActive || includeHidden) ? document : throw new KnowledgeNotFoundException();
    }

    public async Task<IReadOnlyList<AdminKnowledgeDto>> GetAllAsync() =>
        (await repository.GetListAsync(activeOnly: false)).Select(ToAdminDto).ToList();

    public async Task<AdminKnowledgeDto> CreateAsync(string? title, KnowledgeUpload? file, Guid adminId)
    {
        var cleanTitle = ValidateTitle(title);
        var pdf = ValidateFile(file) ?? throw new InvalidKnowledgeException("Pilih file PDF terlebih dahulu.");
        return await GetDtoAsync(await repository.CreateAsync(cleanTitle, pdf, adminId));
    }

    public async Task<AdminKnowledgeDto> UpdateAsync(Guid id, string? title, KnowledgeUpload? file, Guid adminId)
    {
        if (!await repository.UpdateAsync(id, ValidateTitle(title), ValidateFile(file), adminId))
        {
            throw new KnowledgeNotFoundException();
        }
        return await GetDtoAsync(id);
    }

    public async Task SetActiveAsync(Guid id, bool isActive, Guid adminId)
    {
        if (!await repository.SetActiveAsync(id, isActive, adminId))
        {
            throw new KnowledgeNotFoundException();
        }
    }

    public async Task ReorderAsync(ReorderKnowledgeRequest request, Guid adminId)
    {
        var ids = request.Ids ?? [];
        var current = (await repository.GetListAsync(activeOnly: false)).Select(k => k.Id).ToHashSet();
        // Daftar harus berisi tepat semua materi (tidak ada yang hilang / asing / ganda)
        if (ids.Count != current.Count || !current.SetEquals(ids))
        {
            throw new InvalidKnowledgeException("Urutan tidak sesuai dengan materi saat ini. Muat ulang halaman lalu coba lagi.");
        }
        await repository.ReorderAsync(ids, adminId);
    }

    public async Task DeleteAsync(Guid id)
    {
        if (!await repository.DeleteAsync(id))
        {
            throw new KnowledgeNotFoundException();
        }
    }

    private static string ValidateTitle(string? title)
    {
        var clean = title?.Trim() ?? string.Empty;
        return clean.Length is >= TitleMin and <= TitleMax
            ? clean
            : throw new InvalidKnowledgeException($"Judul wajib diisi, {TitleMin}-{TitleMax} karakter.");
    }

    private static KnowledgeFile? ValidateFile(KnowledgeUpload? file)
    {
        if (file is null || file.Data.Length == 0) return null;
        if (file.Data.Length > MaxFileBytes)
        {
            throw new InvalidKnowledgeException($"Ukuran PDF maksimal {MaxFileBytes / (1024 * 1024)} MB.");
        }
        if (file.Data.AsSpan(0, Math.Min(SignatureWindow, file.Data.Length)).IndexOf("%PDF-"u8) < 0)
        {
            throw new InvalidKnowledgeException("File harus berupa PDF.");
        }

        var name = Path.GetFileName(file.FileName.Replace('\\', '/')).Trim();
        if (name.Length == 0) name = "materi.pdf";
        return new KnowledgeFile { FileName = name.Length <= FileNameMax ? name : name[..FileNameMax], Data = file.Data };
    }

    private async Task<AdminKnowledgeDto> GetDtoAsync(Guid id) =>
        ToAdminDto(await repository.GetByIdAsync(id) ?? throw new KnowledgeNotFoundException());

    private static AdminKnowledgeDto ToAdminDto(Knowledge k) => new(k.Id, k.Title, k.FileName, k.FileSize, k.IsActive);
}
