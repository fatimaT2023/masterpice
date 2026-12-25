using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <summary>One colour family for the whole site.</summary>
/// <param name="Hue">Where the greens of the site move to, in degrees. Empty: the colours as they are written.</param>
/// <param name="Strength">How strong the moved colour is (blue and purple look louder than green).</param>
public record SiteColour(string Key, Words Name, Words Feel, double? Hue = null, double Strength = 1);

/// <summary>
/// The colours of the site (Appearance page of the administrator). The style files are written once, in Rafiq's green.
/// For another family every green in them is moved to the chosen colour when the file is sent (see UseDarkCss), so the choice
/// reaches every visitor. The blue and plum of the parents' pages stay: they follow the child. Light colours stay light and dark ones stay dark, so texts stay readable.
/// </summary>
public static partial class SiteColours
{
    public const string Setting = "siteColours";

    public static readonly SiteColour[] All =
    [
        new("rafiq", new("Rafiq green", "أخضر رفيق"), new("The original colours. Calm and natural.", "الألوان الأصلية. هادئة وطبيعية.")),
        new("sea", new("Sea blue", "أزرق البحر"), new("Clear and fresh.", "صافية ومنعشة."), 208, .95),
        new("lavender", new("Lavender", "الخزامى"), new("Soft and dreamy.", "ناعمة وحالمة."), 256, .72),
        new("berry", new("Berry", "التوت"), new("Warm and cheerful.", "دافئة ومرحة."), 332, .72),
    ];

    /// <summary>The family in use. Read from the database once at the start, then changed by SetAsync.</summary>
    public static SiteColour Current { get; private set; } = All[0];

    public static SiteColour? Find(string? key) => All.FirstOrDefault(c => c.Key == key);

    public static async Task LoadAsync(ApplicationDbContext db) =>
        Current = Find((await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.SettingKey == Setting))?.Value) ?? All[0];

    public static void Use(SiteColour colour) => Current = colour;

    /// <summary>A style file with its greens moved to this family.</summary>
    public static string Paint(string css, SiteColour to)
    {
        if (to.Hue == null) return css;
        css = Hex().Replace(css, m => m.Groups[1].Value + Shift(m.Groups[2].Value, to));
        css = Rgb().Replace(css, m => m.Groups[1].Value + Shift(m, to));
        return Triple().Replace(css, m => m.Groups[1].Value + Shift(m, to));
    }

    /// <summary>One colour ("#0f5b52") in this family. The small pictures on the Appearance page use it.</summary>
    public static string Of(SiteColour to, string hex) => "#" + Shift(hex.TrimStart('#'), to);

    private static string Shift(string hex, SiteColour to)
    {
        var full = hex.Length < 6 ? string.Concat(hex.Select(c => new string(c, 2))) : hex;
        if (full.Length is not (6 or 8)) return hex;
        double At(int i) => int.Parse(full.AsSpan(i, 2), NumberStyles.HexNumber) / 255.0;
        return Move(At(0), At(2), At(4), to) is { } c ? $"{Byte(c.R):x2}{Byte(c.G):x2}{Byte(c.B):x2}{full[6..]}" : hex;
    }

    private static string Shift(Match m, SiteColour to)
    {
        double At(int i) => Math.Min(255, int.Parse(m.Groups[i].Value)) / 255.0;
        return Move(At(2), At(3), At(4), to) is { } c ? $"{Byte(c.R)},{Byte(c.G)},{Byte(c.B)}" : m.Value[m.Groups[1].Length..];
    }

    // Only greens and teals move: peach, the blue of the boys' pages, the plum of the girls' pages, red and grey stay.
    private static (double R, double G, double B)? Move(double r, double g, double b, SiteColour to)
    {
        var (h, s, l) = DarkCss.Hsl(r, g, b);
        h *= 360;
        if (to.Hue is not { } hue || s < .02 || h is < 135 or > 200) return null;
        // Blue, purple and red look darker than green, so the strong colours get a little more light.
        if (l < .55) l *= 1.28;
        return DarkCss.Rgb((hue + (h - 172) * .4 + 360) % 360 / 360, s * to.Strength, l);
    }

    private static int Byte(double v) => (int)Math.Round(Math.Clamp(v, 0, 1) * 255);

    [GeneratedRegex(@"((?<=[:\s,(])#|%23)([0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3,4})(?![\w-])")] private static partial Regex Hex();
    [GeneratedRegex(@"(rgba?\(\s*)(\d{1,3})\s*[, ]\s*(\d{1,3})\s*[, ]\s*(\d{1,3})", RegexOptions.IgnoreCase)] private static partial Regex Rgb();
    [GeneratedRegex(@"(--[\w-]+\s*[:,]\s*)(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})(?=\s*[;})!])")] private static partial Regex Triple();
}
