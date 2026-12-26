namespace Bubox.Domain.Entities;

/// <summary>Satu materi Pengetahuan (judul + PDF). Isi PDF dibaca terpisah agar daftar tetap ringan.</summary>
public class Knowledge
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    /// <summary>Nama file asli saat diunggah; hanya untuk admin.</summary>
    public string FileName { get; set; } = string.Empty;
    public int FileSize { get; set; }
    /// <summary>Versi URL PDF.</summary>
    public DateTime FileUpdatedAt { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}

public class KnowledgeFile
{
    public string FileName { get; set; } = string.Empty;
    public byte[] Data { get; set; } = [];
}

/// <summary>PDF untuk dibuka, beserta judulnya sebagai nama file.</summary>
public class KnowledgeDocument
{
    public string Title { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public byte[] Data { get; set; } = [];
}
