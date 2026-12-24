using System.Text.RegularExpressions;

namespace MasterpieceMVC.Services;

// Pages open at /Controller/Action. Until December 2026 their addresses ended in .html (/parent/bookings.html);
// links in e-mails, saved notifications and bookmarks still have that form, so it is translated here.
public static partial class PageLinks
{
    [GeneratedRegex(@"^/(parent|specialist|admin|home|public|meetingZoom)/([a-z]+(?:-[a-z]+)*)\.html$", RegexOptions.IgnoreCase)]
    private static partial Regex OldPath();

    [GeneratedRegex(@"^((?:\.\./(?:parent|specialist|admin|home|public|meetingZoom)/)?)([a-z]+(?:-[a-z]+)*)\.html(?=$|[?#])", RegexOptions.IgnoreCase)]
    private static partial Regex OldLink();

    // "child-profile" → "ChildProfile"
    public static string ActionName(string name) =>
        string.Concat(name.Split('-').Select(part => char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant()));

    // The new address of an old page path, or null when it is not one.
    public static string? FromOldPath(string? path)
    {
        var m = OldPath().Match(path ?? "");
        return m.Success ? Address(m.Groups[1].Value, m.Groups[2].Value) : null;
    }

    // A saved link, which is written from the page it opens on: "messages.html?thread=1" or "../public/help-center.html".
    public static string? Current(string? link)
    {
        if (string.IsNullOrEmpty(link)) return link;
        var m = OldLink().Match(link);
        if (!m.Success) return FromOldPath(link.Split('?', '#')[0]) is { } full ? full + link[link.Split('?', '#')[0].Length..] : link;
        var area = m.Groups[1].Value.Trim('.', '/');
        return (area.Length == 0 ? ActionName(m.Groups[2].Value) : ".." + Address(area, m.Groups[2].Value)) + link[m.Length..];
    }

    private static string Address(string area, string page)
    {
        var action = ActionName(page);
        var controller = area.ToLowerInvariant() switch
        {
            "public" when action is "Login" or "Register" or "ForgotPassword" => "Account",
            "meetingzoom" => "Meeting",
            var other => ActionName(other)
        };
        return "/" + controller + "/" + action;
    }
}
