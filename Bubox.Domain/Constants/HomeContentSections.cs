namespace Bubox.Domain.Constants;

/// <summary>Bagian beranda yang kontennya diatur admin.</summary>
public static class HomeContentSections
{
    /// <summary>"Info terbaru": carousel banner, gambar saja.</summary>
    public const string News = "NEWS";
    /// <summary>"Kebanggaan kami": gambar saja.</summary>
    public const string Pride = "PRIDE";
    /// <summary>"Testimoni": foto + nama + kutipan.</summary>
    public const string Testimonial = "TESTIMONIAL";
    /// <summary>Pop-up promo saat beranda dibuka: gambar 3:4 saja; yang tampil hanya yang aktif paling atas.</summary>
    public const string Popup = "POPUP";
    /// <summary>"Tentang kami": teks saja (body), tanpa gambar; yang tampil hanya yang aktif paling atas.</summary>
    public const string About = "ABOUT";

    public static readonly IReadOnlyList<string> All = [News, Pride, Testimonial, Popup, About];
}
