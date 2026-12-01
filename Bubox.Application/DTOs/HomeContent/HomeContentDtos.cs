namespace Bubox.Application.DTOs.HomeContent;

/// <summary>Satu konten beranda. ImageUrl berversi (?v=…) sehingga aman di-cache lama; null untuk ABOUT (teks saja).</summary>
public record HomeContentDto(
    Guid Id,
    string Section,
    string? Title,
    string? Body,
    string? ImageUrl,
    int SortOrder,
    bool IsActive,
    DateTime UpdatedAt
);

/// <summary>Konten aktif untuk beranda, sudah dikelompokkan per bagian dan diurutkan.</summary>
public record HomePublishedContentDto(
    IReadOnlyList<HomeContentDto> News,
    IReadOnlyList<HomeContentDto> Pride,
    IReadOnlyList<HomeContentDto> Testimonials,
    // Pop-up promo: promo aktif paling atas (null bila tidak ada)
    HomeContentDto? Popup = null,
    // Tentang kami: teks aktif paling atas (null bila tidak ada)
    HomeContentDto? About = null
);

/// <summary>Teks konten dari form admin (multipart). Gambar dikirim sebagai file terpisah.</summary>
public record UpsertHomeContentRequest(
    string? Section,
    string? Title,
    string? Body
);

public record SetHomeContentActiveRequest(bool IsActive);

public record ReorderHomeContentRequest(string Section, List<Guid> Ids);

/// <summary>Isi gambar konten untuk endpoint gambar.</summary>
public record HomeContentImageResult(byte[] Data, string ContentType);
