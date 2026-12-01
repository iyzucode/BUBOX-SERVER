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

    public static readonly IReadOnlyList<string> All = [News, Pride, Testimonial];
}
