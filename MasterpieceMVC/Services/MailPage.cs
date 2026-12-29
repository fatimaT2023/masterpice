using System.Net;
using System.Net.Mail;
using System.Text;

namespace MasterpieceMVC.Services;

/// <summary>
/// How an e-mail of the site looks. Mail programs know little CSS, so this is made of tables with the style on each piece.
/// The pictures travel inside the message: they show even when the site is not on the internet.
/// </summary>
public sealed class MailPage
{
    private const string Font = "font-family:-apple-system,'Segoe UI',Tahoma,Arial,sans-serif;";
    private const string Ink = "#123f38", Soft = "#4b6660", Green = "#0f5c4d", Back = "#e9f3ef";
    private readonly string html, text;
    private readonly bool picture;

    private MailPage(string html, string text, bool picture) => (this.html, this.text, this.picture) = (html, text, picture);

    private static string E(string s) => WebUtility.HtmlEncode(s);

    /// <summary>The Arabic part, then the same in English, each with its own button.</summary>
    public static MailPage Bilingual(Words title, Words body, Words button, string link, Words? note, bool picture, (Words Label, Words Value)[] facts)
    {
        string Part(bool arabic)
        {
            string Say(Words w) => arabic ? w.Arabic : w.English;
            var side = arabic ? "right" : "left";
            var rows = string.Concat(facts.Select((f, i) => $"""
                <tr><td style="{Font}padding:11px 16px;font-size:14px;color:{Soft};text-align:{side};white-space:nowrap;vertical-align:top;{(i > 0 ? "border-top:1px solid #dcebe5;" : "")}">{E(Say(f.Label))}</td>
                <td style="{Font}padding:11px 16px;font-size:15px;font-weight:bold;color:{Ink};text-align:{side};width:100%;{(i > 0 ? "border-top:1px solid #dcebe5;" : "")}"><bdi>{E(Say(f.Value))}</bdi></td></tr>
                """));
            return $"""
                <tr><td dir="{(arabic ? "rtl" : "ltr")}" lang="{(arabic ? "ar" : "en")}" style="padding:{(arabic ? "34px 32px 32px" : "30px 32px 34px")};text-align:{side}">
                  <h1 style="{Font}margin:0 0 12px;font-size:{(arabic ? 26 : 21)}px;line-height:1.35;font-weight:bold;color:{Ink}">{E(Say(title))}</h1>
                  <p style="{Font}margin:0;font-size:{(arabic ? 17 : 15)}px;line-height:1.75;color:#2b4a44">{E(Say(body))}</p>
                  {(rows == "" ? "" : $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin-top:20px;background:#f3f9f6;border-radius:14px">{rows}</table>""")}
                  <table role="presentation" cellpadding="0" cellspacing="0" style="margin-top:24px"><tr>
                    <td bgcolor="{(arabic ? Green : "#ffffff")}" style="border-radius:99px;border:1.5px solid {Green}"><a href="{E(link)}" style="{Font}display:inline-block;padding:{(arabic ? "14px 34px" : "11px 26px")};font-size:{(arabic ? 16 : 15)}px;font-weight:bold;color:{(arabic ? "#ffffff" : Green)};text-decoration:none">{E(Say(button))}</a></td>
                  </tr></table>
                  {(note == null ? "" : $"""<p style="{Font}margin:20px 0 0;font-size:13px;line-height:1.7;color:{Soft}">{E(Say(note))}</p>""")}
                </td></tr>
                """;
        }

        var foot = $"""
            <p dir="rtl" style="{Font}margin:0 0 4px;font-size:13px;line-height:1.7;color:{Soft}">الزر ما فتح؟ انسخوا هذا الرابط إلى المتصفح.</p>
            <p dir="ltr" style="{Font}margin:0 0 8px;font-size:13px;line-height:1.6;color:{Soft}">Button not opening? Copy this link into your browser.</p>
            <p dir="ltr" style="{Font}margin:0 0 22px;font-size:12px;line-height:1.6;word-break:break-all"><a href="{E(link)}" style="color:#0b6a58">{E(link)}</a></p>
            """;
        var plain = new StringBuilder();
        foreach (var arabic in new[] { true, false })
        {
            string Say(Words w) => arabic ? w.Arabic : w.English;
            plain.AppendLine(Say(title)).AppendLine().AppendLine(Say(body));
            foreach (var (label, value) in facts) plain.AppendLine($"{Say(label)}: {Say(value)}");
            plain.AppendLine().AppendLine($"{Say(button)}: {link}");
            if (note != null) plain.AppendLine().AppendLine(Say(note));
            plain.AppendLine().AppendLine(arabic ? "----------" : "Rafiq · رفيق").AppendLine();
        }
        var line = """<tr><td style="padding:0 32px"><div style="border-top:1px solid #dcebe5;font-size:0;line-height:0">&nbsp;</div></td></tr>""";
        return new(Frame(body.Arabic, Part(true) + line + Part(false), foot, picture), plain.ToString(), picture);
    }

    /// <summary>A message a person of the team wrote: their words, in the same frame.</summary>
    public static MailPage Letter(string title, string words)
    {
        words = words.ReplaceLineEndings("\n");
        var part = $"""
            <tr><td dir="auto" style="padding:34px 32px">
              <h1 dir="auto" style="{Font}margin:0 0 14px;font-size:24px;line-height:1.35;font-weight:bold;color:{Ink}">{E(title)}</h1>
              <p dir="auto" style="{Font}margin:0;font-size:16px;line-height:1.75;color:#2b4a44">{E(words).Replace("\n", "<br>")}</p>
            </td></tr>
            """;
        return new(Frame(words, part, "", false), title + "\n\n" + words + "\n\nRafiq · رفيق", false);
    }

    private static string Frame(string preview, string parts, string foot, bool picture) => $"""
        <!DOCTYPE html>
        <html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="color-scheme" content="light"><meta name="supported-color-schemes" content="light"></head>
        <body style="margin:0;padding:0;background:{Back}">
        <div style="display:none;max-height:0;overflow:hidden;opacity:0">{E(preview.Length > 140 ? preview[..140] : preview)}</div>
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" bgcolor="{Back}"><tr><td align="center" style="padding:24px 12px">
          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" bgcolor="#ffffff" style="max-width:600px;border-radius:24px;overflow:hidden">
            <tr><td bgcolor="{Green}" style="font-size:0;line-height:0"><img src="cid:rafiq-top" width="600" alt="رفيق · Rafiq" style="{Font}display:block;width:100%;height:auto;border:0;font-size:24px;line-height:2.5;color:#ffffff;text-align:center"></td></tr>
            {(picture ? """<tr><td style="font-size:0;line-height:0"><img src="cid:rafiq-room" width="600" alt="" style="display:block;width:100%;height:auto;border:0"></td></tr>""" : "")}
            {parts}
          </table>
          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:600px"><tr><td align="center" style="padding:22px 20px 8px;text-align:center">
            {foot}
            <p style="{Font}margin:0;font-size:13px;line-height:1.7;color:{Soft}"><b style="color:{Green}">رفيق · Rafiq</b><br>كل طفل له وتيرته · Every child has their own pace</p>
          </td></tr></table>
        </td></tr></table>
        </body></html>
        """;

    /// <summary>Puts the page, its pictures and a version in plain words into the message.</summary>
    public void WriteTo(MailMessage mail, string pictures)
    {
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(text, Encoding.UTF8, "text/plain"));
        var page = AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, "text/html");
        page.LinkedResources.Add(new LinkedResource(Path.Combine(pictures, "top.jpg"), "image/jpeg") { ContentId = "rafiq-top" });
        if (picture) page.LinkedResources.Add(new LinkedResource(Path.Combine(pictures, "room.jpg"), "image/jpeg") { ContentId = "rafiq-room" });
        mail.AlternateViews.Add(page);
    }
}
