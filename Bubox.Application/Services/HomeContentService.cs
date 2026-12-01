using Bubox.Application.DTOs.HomeContent;
using Bubox.Application.Exceptions;
using Bubox.Application.Interfaces;
using Bubox.Domain.Constants;
using Bubox.Domain.Entities;
using Bubox.Domain.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Bubox.Application.Services;

/// <summary>
/// Konten beranda yang diatur admin: Info terbaru (banner) & Kebanggaan kami (gambar saja),
/// Testimoni (foto + nama + kutipan), Pop-up promo (gambar saja) dan Tentang kami (teks saja);
/// untuk Pop-up promo & Tentang kami hanya yang aktif paling atas yang tampil.
/// </summary>
public class HomeContentService(IHomeContentRepository repository, IConfiguration configuration) : IHomeContentService
{
    /// <summary>Gambar sudah diperkecil di aplikasi admin; batas ini hanya pengaman.</summary>
    private const int DefaultMaxImageBytes = 2 * 1024 * 1024;

    private const int NameMax = 60;
    private const int QuoteMin = 5;
    private const int QuoteMax = 280;
    private const int AboutMin = 20;
    private const int AboutMax = 600;

    public int MaxImageBytes =>
        int.TryParse(configuration["HomeContent:MaxImageBytes"], out var configured) && configured > 0
            ? configured
            : DefaultMaxImageBytes;

    public async Task<HomePublishedContentDto> GetPublishedAsync()
    {
        var items = (await repository.GetListAsync(activeOnly: true)).Select(ToDto).ToList();
        return new HomePublishedContentDto(
            News: items.Where(i => i.Section == HomeContentSections.News).ToList(),
            Pride: items.Where(i => i.Section == HomeContentSections.Pride).ToList(),
            Testimonials: items.Where(i => i.Section == HomeContentSections.Testimonial).ToList(),
            Popup: items.FirstOrDefault(i => i.Section == HomeContentSections.Popup),
            About: items.FirstOrDefault(i => i.Section == HomeContentSections.About));
    }

    public async Task<HomeContentImageResult?> GetImageAsync(Guid id)
    {
        var image = await repository.GetImageAsync(id);
        // ABOUT tidak punya gambar
        return image?.Data is { Length: > 0 } data && image.ContentType is { } contentType
            ? new HomeContentImageResult(data, contentType)
            : null;
    }

    public async Task<IReadOnlyList<HomeContentDto>> GetAllAsync() =>
        (await repository.GetListAsync(activeOnly: false)).Select(ToDto).ToList();

    public async Task<HomeContentDto> CreateAsync(UpsertHomeContentRequest request, byte[]? image, Guid adminId)
    {
        var section = NormalizeSection(request.Section);
        var (title, body) = ValidateText(section, request.Title, request.Body);
        // Tentang kami: teks saja, gambar yang terkirim diabaikan. Bagian lain wajib bergambar.
        var picture = section == HomeContentSections.About
            ? null
            : ValidateImage(image) ?? throw new InvalidHomeContentException("Pilih gambar terlebih dahulu.");

        var nowUtc = DateTime.UtcNow;
        var content = new HomeContent
        {
            Id = Guid.NewGuid(),
            Section = section,
            Title = title,
            Body = body,
            ImageContentType = picture?.ContentType,
            // Konten baru tampil paling belakang; urutan diatur lewat tombol naik/turun
            SortOrder = await repository.GetNextSortOrderAsync(section),
            IsActive = true,
            CreatedBy = adminId,
            UpdatedBy = adminId,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc
        };
        await repository.CreateAsync(content, picture);
        return await GetDtoAsync(content.Id);
    }

    public async Task<HomeContentDto> UpdateAsync(Guid id, UpsertHomeContentRequest request, byte[]? image, Guid adminId)
    {
        var content = await repository.GetByIdAsync(id) ?? throw new HomeContentNotFoundException();
        // Bagian tidak bisa dipindah: bentuk kontennya berbeda
        var (title, body) = ValidateText(content.Section, request.Title, request.Body);
        var picture = content.Section == HomeContentSections.About ? null : ValidateImage(image);

        content.Title = title;
        content.Body = body;
        content.UpdatedBy = adminId;
        content.UpdatedAt = DateTime.UtcNow;
        await repository.UpdateAsync(content, picture);
        return await GetDtoAsync(id);
    }

    public async Task<HomeContentDto> SetActiveAsync(Guid id, bool isActive, Guid adminId)
    {
        _ = await repository.GetByIdAsync(id) ?? throw new HomeContentNotFoundException();
        await repository.SetActiveAsync(id, isActive, adminId);
        return await GetDtoAsync(id);
    }

    public async Task<IReadOnlyList<HomeContentDto>> ReorderAsync(ReorderHomeContentRequest request, Guid adminId)
    {
        var section = NormalizeSection(request.Section);
        var ids = request.Ids ?? [];
        var current = (await repository.GetListAsync(activeOnly: false)).Where(c => c.Section == section).Select(c => c.Id).ToHashSet();
        // Daftar harus berisi tepat semua konten di bagian itu (tidak ada yang hilang / asing / ganda)
        if (ids.Count != current.Count || ids.Distinct().Count() != ids.Count || !ids.All(current.Contains))
        {
            throw new InvalidHomeContentException("Urutan tidak sesuai dengan konten saat ini. Muat ulang halaman lalu coba lagi.");
        }

        await repository.ReorderAsync(section, ids, adminId);
        return (await GetAllAsync()).Where(c => c.Section == section).ToList();
    }

    public async Task DeleteAsync(Guid id)
    {
        if (!await repository.DeleteAsync(id))
        {
            throw new HomeContentNotFoundException();
        }
    }

    // ==========================================
    // Validasi & pemetaan
    // ==========================================

    private static string NormalizeSection(string? section)
    {
        var value = section?.Trim().ToUpperInvariant() ?? string.Empty;
        return HomeContentSections.All.Contains(value)
            ? value
            : throw new InvalidHomeContentException("Bagian beranda tidak dikenal.");
    }

    /// <summary>Teks wajib sesuai bentuk bagian; teks yang tidak dipakai bagian itu dibuang.</summary>
    private static (string? Title, string? Body) ValidateText(string section, string? rawTitle, string? rawBody)
    {
        var title = string.IsNullOrWhiteSpace(rawTitle) ? null : rawTitle.Trim();
        var body = string.IsNullOrWhiteSpace(rawBody) ? null : rawBody.Trim();

        switch (section)
        {
            case HomeContentSections.About:
                if (body is null || body.Length < AboutMin || body.Length > AboutMax)
                {
                    throw new InvalidHomeContentException($"Teks tentang kami wajib diisi, {AboutMin}-{AboutMax} karakter.");
                }
                return (null, body);

            // Info terbaru, Kebanggaan kami & Pop-up promo: gambar saja
            case HomeContentSections.News:
            case HomeContentSections.Pride:
            case HomeContentSections.Popup:
                return (null, null);

            default: // Testimoni
                if (title is null || title.Length < 2 || title.Length > NameMax)
                {
                    throw new InvalidHomeContentException($"Nama wajib diisi, 2-{NameMax} karakter.");
                }
                if (body is null || body.Length < QuoteMin || body.Length > QuoteMax)
                {
                    throw new InvalidHomeContentException($"Kutipan testimoni wajib diisi, {QuoteMin}-{QuoteMax} karakter.");
                }
                return (title, body);
        }
    }

    private HomeContentImage? ValidateImage(byte[]? data)
    {
        if (data is null || data.Length == 0) return null;
        if (data.Length > MaxImageBytes)
        {
            throw new InvalidHomeContentException($"Ukuran gambar maksimal {MaxImageBytes / (1024 * 1024.0):0.#} MB.");
        }

        var contentType = AvatarImage.DetectContentType(data)
            ?? throw new InvalidHomeContentException("Gambar harus berupa JPG, PNG, atau WebP.");
        return new HomeContentImage { ContentType = contentType, Data = data };
    }

    private async Task<HomeContentDto> GetDtoAsync(Guid id) =>
        ToDto(await repository.GetByIdAsync(id) ?? throw new HomeContentNotFoundException());

    private static HomeContentDto ToDto(HomeContent c) => new(
        Id: c.Id,
        Section: c.Section,
        Title: c.Title,
        Body: c.Body,
        ImageUrl: c.ImageContentType is null
            ? null
            : $"/api/HomeContent/Image/{c.Id}?v={new DateTimeOffset(DateTime.SpecifyKind(c.UpdatedAt, DateTimeKind.Utc)).ToUnixTimeSeconds()}",
        SortOrder: c.SortOrder,
        IsActive: c.IsActive,
        UpdatedAt: c.UpdatedAt);
}
