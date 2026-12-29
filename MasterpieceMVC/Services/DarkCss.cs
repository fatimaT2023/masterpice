using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MasterpieceMVC.Services;

/// <summary>
/// Dark mode. The site has one set of style files, written for light mode. When the visitor chose dark mode
/// (cookie "rafiqMode"), each style file is sent with a second half: the same rules, for html[data-mode=dark],
/// with every colour changed for its use (surface, text, border or shadow). Light mode gets the files as they are,
/// and a change in a style file reaches dark mode by itself. The colours of the site (SiteColours) are applied here too. Corrections by hand are in wwwroot/shared/dark.css.
/// </summary>
public static partial class DarkCss
{
    public const string Cookie = "rafiqMode";
    public static bool IsDark(HttpRequest request) => request.Cookies[Cookie] == "dark";

    // The neutral surface (what was white) follows the page: green, blue for boys, plum for girls. Set in dark.css.
    private const string Surface = "var(--dk-surface,27,43,43)";
    private const string Page = "var(--dk-page,16,38,36)"; // what was off-white
    private static readonly string Build = typeof(DarkCss).Module.ModuleVersionId.ToString("N")[..8];
    private static readonly ConcurrentDictionary<string, (DateTimeOffset Changed, string Css)> Made = new();

    public static void UseDarkCss(this WebApplication app) => app.Use(async (context, next) =>
    {
        var request = context.Request;
        var path = request.Path.Value ?? "";
        var colour = SiteColours.Current;
        // dark.css is written for dark mode already, and a *.scene.css file draws its own day and night; it only follows the colours of the site.
        var dark = (IsDark(request) || request.Query["m"] == "dark") && !path.EndsWith("/dark.css", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".scene.css", StringComparison.OrdinalIgnoreCase);
        if (!HttpMethods.IsGet(request.Method) || !path.EndsWith(".css", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/lib/", StringComparison.OrdinalIgnoreCase) || !(dark || colour.Hue != null)
            || app.Environment.WebRootFileProvider.GetFileInfo(path) is not { Exists: true } file)
        {
            await next();
            return;
        }
        var tag = $"\"{file.LastModified.UtcTicks:x}-{(dark ? "dark" : "light")}-{colour.Key}-{Build}\"";
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.Headers.Vary = "Cookie";
        context.Response.Headers.ETag = tag;
        if (request.Headers.IfNoneMatch.ToString().Contains(tag)) { context.Response.StatusCode = StatusCodes.Status304NotModified; return; }
        var key = $"{path}|{dark}|{colour.Key}";
        if (!Made.TryGetValue(key, out var made) || made.Changed != file.LastModified)
        {
            using var reader = new StreamReader(file.CreateReadStream(), Encoding.UTF8);
            var light = SiteColours.Paint(await reader.ReadToEndAsync(), colour);
            made = (file.LastModified, !dark ? light : LocalImport().Replace(light, "$1$2?m=dark$3") + "\n@media screen{\n" + Rules(Comment().Replace(light, " ")) + "\n}\n");
            Made[key] = made;
        }
        context.Response.ContentType = "text/css; charset=utf-8";
        await context.Response.WriteAsync(made.Css);
    });

    // ---------- Rules ----------

    private static string Rules(string css)
    {
        var output = new StringBuilder();
        var at = 0;
        while (at < css.Length)
        {
            var open = Find(css, at, '{', ';');
            if (open < 0) break;
            var head = css[at..open].Trim().TrimStart('\uFEFF', '}').Trim();
            if (css[open] == ';') { at = open + 1; continue; } // @import, @charset
            var close = Close(css, open);
            var body = css[(open + 1)..close];
            at = close + 1;
            if (head.StartsWith('@'))
            {
                // Keyframes, fonts and print stay as they are.
                if (head.StartsWith("@supports") || (head.StartsWith("@media") && !PrintOnly().IsMatch(head)))
                    if (Rules(body) is { Length: > 0 } inner) output.Append(head).Append("{\n").Append(inner).Append("}\n");
                continue;
            }
            var lines = new StringBuilder();
            foreach (var declaration in Split(body, ';'))
            {
                var colon = declaration.IndexOf(':');
                if (colon < 1) continue;
                var name = declaration[..colon].Trim();
                Declare(lines, name.StartsWith("--") ? name : name.ToLowerInvariant(), declaration[(colon + 1)..].Trim());
            }
            if (lines.Length > 0) output.Append(string.Join(",", Split(head, ',').Select(Scope))).Append('{').Append(lines).Append("}\n");
        }
        return output.ToString();
    }

    // Every selector gets the same extra weight, so the dark rules win over the light ones and keep their order among themselves.
    private static string Scope(string selector)
    {
        selector = selector.Trim();
        var root = Root().Match(selector);
        return root.Success ? root.Value + "[data-mode=dark]" + selector[root.Length..] : "[data-mode=dark] " + selector;
    }

    // The white light on the glass buttons: softer on a dark page.
    private static readonly Dictionary<string, string> GlassLight = new() { ["--gb-shine"] = ".16", ["--glass-shine"] = ".16", ["--gb-sheen"] = ".07", ["--glass-sheen"] = ".07" };

    private static void Declare(StringBuilder lines, string name, string value)
    {
        if (name.StartsWith("--"))
        {
            // A colour variable can be used for a surface here and for text there: one version for each use.
            if (GlassLight.TryGetValue(name, out var weak)) lines.Append(name).Append(':').Append(weak).Append(';');
            if (!ColourLike().IsMatch(value)) return;
            foreach (var (use, end) in Uses) lines.Append(name).Append(end).Append(':').Append(Value(value, use)).Append(';');
            return;
        }
        Use? found = name switch
        {
            _ when name.StartsWith("background") => Use.Surface,
            "color" or "caret-color" or "-webkit-text-fill-color" or "accent-color" => Use.Text,
            _ when name.StartsWith("text-decoration") => Use.Text,
            "fill" or "stroke" => Use.Drawing,
            "border-radius" or "border-collapse" or "border-spacing" => null,
            _ when name.StartsWith("border") && name.EndsWith("radius") => null,
            _ when name.StartsWith("border") || name.StartsWith("outline") => Use.Border,
            "box-shadow" or "text-shadow" => Use.Shadow,
            _ => null
        };
        // Values without a colour (none, 0, transparent) are repeated too: they cancel a colour set by another rule.
        if (found is { } u) lines.Append(name).Append(':').Append(Value(value, u)).Append(';');
    }

    // ---------- Values ----------

    private enum Use { Surface, Text, Border, Shadow, Drawing }
    private static readonly (Use, string)[] Uses = [(Use.Surface, "--bg"), (Use.Text, "--tx"), (Use.Border, "--bd"), (Use.Shadow, "--sh")];
    private static string End(Use use) => use switch { Use.Surface => "--bg", Use.Border => "--bd", Use.Shadow => "--sh", _ => "--tx" };

    private static string Value(string value, Use use)
    {
        if (use == Use.Shadow)
        {
            // "0 0 0 3px colour" is a ring around the element, so it is coloured as a border.
            var parts = Split(value, ',');
            if (parts.Count > 1 && !Triple().IsMatch(value)) return string.Join(",", parts.Select(p => Value(p, use)));
            if (Ring().IsMatch(value)) use = Use.Border;
        }
        if (Triple().Match(value) is { Success: true } t)
        {
            var (colour, surface) = Change(Number(t.Groups[1].Value) / 255, Number(t.Groups[2].Value) / 255, Number(t.Groups[3].Value) / 255, 1, use);
            return surface ?? $"{Byte(colour.R)},{Byte(colour.G)},{Byte(colour.B)}";
        }
        var output = new StringBuilder();
        var at = 0;
        while (at < value.Length)
        {
            var match = Token().Match(value, at);
            if (!match.Success) { output.Append(value, at, value.Length - at); break; }
            output.Append(value, at, match.Index - at);
            var word = match.Value;
            at = match.Index + match.Length;
            if (word[0] is '"' or '\'') output.Append(word);
            else if (word.EndsWith('('))
            {
                var close = Close(value, at - 1);
                var inside = value[at..Math.Min(close, value.Length)];
                at = Math.Min(close + 1, value.Length);
                output.Append(word.ToLowerInvariant() switch
                {
                    "url(" => word + inside + ")",
                    "var(" => Variable(inside, use),
                    _ => Function(word, inside, use)
                });
            }
            else output.Append(Written(word) is { } c ? Write(c, use) : word);
        }
        return output.ToString();
    }

    private static string Variable(string inside, Use use)
    {
        var comma = inside.IndexOf(',');
        var name = (comma < 0 ? inside : inside[..comma]).Trim();
        var fallback = comma < 0 ? "" : "," + Value(inside[(comma + 1)..], use);
        return $"var({name}{End(use)},var({name}{fallback}))";
    }

    private static string Function(string word, string inside, Use use)
    {
        // rgba(255,255,255,var(--opacity)): the colour changes, the opacity stays. The light on the glass buttons stays white.
        if (NumbersThenVariable().Match(inside) is { Success: true } n && !inside.Contains("--gb-") && !inside.Contains("--glass-s"))
            return word + Value(n.Groups[1].Value, use) + "," + n.Groups[2].Value + ")";
        // rgba(var(--accent-rgb),.12): a light touch of a strong colour has to be a light colour on a dark page.
        if (inside.Contains("var(")) return word + Value(inside, use == Use.Surface && FaintEnd().IsMatch(inside) && !LightName().IsMatch(inside) ? Use.Text : use) + ")";
        var p = inside.Split([',', ' ', '/'], StringSplitOptions.RemoveEmptyEntries);
        var alpha = p.Length > 3 ? Part(p[3], 1) : 1;
        if (p.Length >= 3 && word is "rgb(" or "rgba(") return Write((Part(p[0], 255), Part(p[1], 255), Part(p[2], 255), alpha), use);
        if (p.Length >= 3 && word is "hsl(" or "hsla(")
        {
            var (r, g, b) = Rgb(Number(p[0]) / 360, Part(p[1], 100), Part(p[2], 100));
            return Write((r, g, b, alpha), use);
        }
        return word + Value(inside, use) + ")";
    }

    private static string Write((double R, double G, double B, double A) c, Use use)
    {
        var (n, surface) = Change(c.R, c.G, c.B, c.A, use);
        var alpha = n.A.ToString("0.###", CultureInfo.InvariantCulture);
        return surface != null ? $"rgba({surface},{alpha})" : $"rgba({Byte(n.R)},{Byte(n.G)},{Byte(n.B)},{alpha})";
    }

    /// <summary>The colour for dark mode; Surface is set when it is one of the two neutral colours of the page.</summary>
    private static ((double R, double G, double B, double A) Colour, string? Surface) Change(double r, double g, double b, double a, Use use)
    {
        var (h, s, l) = Hsl(r, g, b);
        var white = l > .985 || (l > .96 && s < .12);
        if (use == Use.Drawing) use = l < .72 || white || (s > .5 && l < .85) ? Use.Text : Use.Surface;
        if (use == Use.Surface && l < .6 && a < .35) use = Use.Text;
        switch (use)
        {
            case Use.Surface:
                if (white) return ((r, g, b, a), Surface);
                if (l > .88 && (1 - Math.Abs(2 * l - 1)) * s < .07) return ((r, g, b, a), Page); // off-white, cream, pale grey
                if (l < .5) return ((r, g, b, a), null);
                s = l > .85 ? Math.Min(.3, s * .42) : s * .7;
                l = Line(l, (.5, .46), (.6, .4), (.75, .33), (.85, .27), (.93, .215), (.985, .175));
                break;
            case Use.Text:
                if (l > .72) return ((r, g, b, a), null);
                if (s > .3 && l > .22) { s *= .85; l = .77; break; } // a colour, not ink: it stays a colour
                s *= l < .32 ? .45 : .8;
                l = Line(l, (0, .95), (.2, .91), (.32, .82), (.45, .75), (.6, .72), (.72, .74));
                break;
            case Use.Border:
                if (white) return ((1, 1, 1, a * .13), null);
                if (l > .6) { s *= .4; l = Line(l, (.6, .5), (.8, .36), (.95, .3)); }
                else { s *= .6; l = Line(l, (0, .85), (.6, .68)); }
                break;
            case Use.Shadow:
                if (l > .6) return ((1, 1, 1, a * .07), null);
                return ((r * .12, g * .12, b * .12, Math.Min(.6, a * 1.5)), null);
        }
        var (nr, ng, nb) = Rgb(h, s, l);
        return ((nr, ng, nb, a), null);
    }

    private static double Line(double x, params (double X, double Y)[] points)
    {
        for (var i = 1; i < points.Length; i++)
            if (x <= points[i].X)
                return points[i - 1].Y + (points[i].Y - points[i - 1].Y) * Math.Max(0, x - points[i - 1].X) / (points[i].X - points[i - 1].X);
        return points[^1].Y;
    }

    // ---------- Colours ----------

    private static (double, double, double, double)? Written(string word)
    {
        if (word.Equals("white", StringComparison.OrdinalIgnoreCase)) return (1, 1, 1, 1);
        if (word.Equals("black", StringComparison.OrdinalIgnoreCase)) return (0, 0, 0, 1);
        if (word[0] != '#') return null;
        var h = word[1..];
        if (h.Length is 3 or 4) h = string.Concat(h.Select(c => new string(c, 2)));
        if (h.Length is not (6 or 8)) return null;
        double At(int i) => int.Parse(h.AsSpan(i, 2), NumberStyles.HexNumber) / 255.0;
        return (At(0), At(2), At(4), h.Length == 8 ? At(6) : 1);
    }

    private static int Byte(double v) => (int)Math.Round(Math.Clamp(v, 0, 1) * 255);
    private static double Number(string s) => double.TryParse(LeadingNumber().Match(s).Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0;
    private static double Part(string s, double full) => s.TrimEnd().EndsWith('%') ? Number(s) / 100 : Number(s) / full;

    internal static (double H, double S, double L) Hsl(double r, double g, double b)
    {
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, d = max - min;
        if (d < 1e-6) return (0, 0, l);
        var s = l > .5 ? d / (2 - max - min) : d / (max + min);
        var h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return (h / 6, s, l);
    }

    internal static (double, double, double) Rgb(double h, double s, double l)
    {
        double q = l < .5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
        double Channel(double t)
        {
            t = (t + 1) % 1;
            return t < 1 / 6.0 ? p + (q - p) * 6 * t : t < .5 ? q : t < 2 / 3.0 ? p + (q - p) * (2 / 3.0 - t) * 6 : p;
        }
        return (Channel(h + 1 / 3.0), Channel(h), Channel(h - 1 / 3.0));
    }

    // ---------- Reading the text ----------

    /// <summary>The next of the two characters, outside quotes and brackets.</summary>
    private static int Find(string s, int from, char one, char two)
    {
        for (int i = from, depth = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '\\') i++;
            else if (c is '"' or '\'') { i = Quote(s, i); if (i < 0) return -1; }
            else if (depth == 0 && (c == one || c == two)) return i;
            else if (c is '(' or '[') depth++;
            else if (c is ')' or ']') depth--;
        }
        return -1;
    }

    private static int Quote(string s, int i)
    {
        for (var q = s[i++]; i < s.Length; i++)
            if (s[i] == '\\') i++;
            else if (s[i] == q) return i;
        return -1;
    }

    private static int Close(string s, int open)
    {
        char a = s[open], b = a == '{' ? '}' : ')';
        for (int i = open, depth = 0; i < s.Length; i++)
        {
            if (s[i] == '\\') i++;
            else if (s[i] is '"' or '\'') { i = Quote(s, i); if (i < 0) break; }
            else if (s[i] == a) depth++;
            else if (s[i] == b && --depth == 0) return i;
        }
        return s.Length;
    }

    private static List<string> Split(string s, char separator)
    {
        var parts = new List<string>();
        var at = 0;
        for (int next; (next = Find(s, at, separator, separator)) >= 0; at = next + 1) parts.Add(s[at..next]);
        parts.Add(s[at..]);
        return parts.Where(p => p.Trim().Length > 0).ToList();
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)] private static partial Regex Comment();
    [GeneratedRegex(@"(@import\s+url\(['""]?)((?!https?:)[^'"")]+\.css)(['""]?\))")] private static partial Regex LocalImport();
    [GeneratedRegex(@"^@media\s+print\b")] private static partial Regex PrintOnly();
    [GeneratedRegex(@"^(html|:root|:is\([^()]*\bhtml\))(?![\w-])")] private static partial Regex Root();
    [GeneratedRegex(@"#[0-9a-fA-F]{3,8}\b|\b(rgba?|hsla?|var|color-mix)\(|\b(white|black|transparent|none|currentColor)\b|^\s*\d+\s*,\s*\d+\s*,\s*\d+\s*$", RegexOptions.IgnoreCase)] private static partial Regex ColourLike();
    [GeneratedRegex(@"^\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*(!important)?\s*$")] private static partial Regex Triple();
    [GeneratedRegex(@"^\s*(\d+\s*,\s*\d+\s*,\s*\d+)\s*,(.*var\(.*)$", RegexOptions.Singleline)] private static partial Regex NumbersThenVariable();
    [GeneratedRegex(@"^\s*(inset\s+)?0(px)?\s+0(px)?\s+0(px)?\s+[\d.]{1,3}px\s")] private static partial Regex Ring();
    [GeneratedRegex(@"var\(--[\w-]*(back|surf|white|glass|paper)", RegexOptions.IgnoreCase)] private static partial Regex LightName();
    [GeneratedRegex(@"[,/]\s*(0?\.[0-3]\d*|\d%|[12]\d%)\s*$")] private static partial Regex FaintEnd();
    [GeneratedRegex(@"""(?:[^""\\]|\\.)*""|'(?:[^'\\]|\\.)*'|[a-zA-Z-]+\(|#[0-9a-fA-F]{3,8}\b|(?<![\w-])(?:white|black)(?![\w-])", RegexOptions.IgnoreCase)] private static partial Regex Token();
    [GeneratedRegex(@"-?[\d.]+")] private static partial Regex LeadingNumber();
}
