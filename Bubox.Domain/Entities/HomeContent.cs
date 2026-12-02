namespace Bubox.Domain.Entities;

/// <summary>Satu konten beranda (banner Info terbaru, kartu Kebanggaan kami, atau Testimoni).</summary>
public class HomeContent
{
    public Guid Id { get; set; }
    /// <summary>NEWS | PRIDE | TESTIMONIAL (lihat HomeContentSections).</summary>
    public string Section { get; set; } = string.Empty;
    /// <summary>TESTIMONIAL: nama pemberi testimoni. NEWS & PRIDE: null.</summary>
    public string? Title { get; set; }
    /// <summary>TESTIMONIAL: kutipan. Lainnya: null.</summary>
    public string? Body { get; set; }
    public string ImageContentType { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public Guid? CreatedBy { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Isi gambar konten beranda (dibaca terpisah dari daftar agar daftar tetap ringan).</summary>
public class HomeContentImage
{
    public string ContentType { get; set; } = string.Empty;
    public byte[] Data { get; set; } = [];
}
