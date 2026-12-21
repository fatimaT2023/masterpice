using System.Net;
using System.Net.Mail;
using System.Threading.Channels;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace MasterpieceMVC.Services;

// Sends the site's e-mails through SMTP (Gmail by default; settings: "Email" in appsettings.json).
// Email:Address and Email:AppPassword belong in user secrets, never in a file in the repository.
// Messages wait in a queue and are sent in the background, so a page never waits for the mail server.
public class EmailService(IConfiguration config, IServer server, ILogger<EmailService> log) : BackgroundService
{
    private sealed record Message(string To, string Subject, string Html);
    private readonly Channel<Message> queue = Channel.CreateBounded<Message>(200);

    private string Host => config["Email:Host"] ?? "smtp.gmail.com";
    private string? Address => config["Email:Address"]?.Trim();
    private string? Password => config["Email:AppPassword"]?.Replace(" ", "");
    private bool LocalServer => Host is "localhost" or "127.0.0.1";   // a fake mail server, used by the tests

    public bool Ready => !string.IsNullOrEmpty(Address) && !string.IsNullOrEmpty(Password);

    // Bilingual message with one button. All text is encoded here, so names typed by users are safe to pass.
    // Path starts with "/". Returns false when the message was not queued.
    public bool Queue(string? to, string subject, string arabic, string english, string buttonArabic, string buttonEnglish, string path)
    {
        if (!Ready || !MailAddress.TryCreate(to, out var address)) return false;
        if (!LocalServer && IsReserved(address.Host)) return false;   // demo and test accounts have no real mailbox
        static string E(string s) => WebUtility.HtmlEncode(s);
        var link = E(SiteUrl() + path);
        var html = $"""
            <div style="font-family:Tahoma,Arial,sans-serif;max-width:520px;margin:auto;color:#0f2f2e;line-height:1.7">
              <h2 style="color:#0b7a75">رفيق · RAFIQ</h2>
              <p dir="rtl" style="text-align:right">{E(arabic)}</p>
              <p dir="ltr" style="text-align:left">{E(english)}</p>
              <p style="text-align:center;margin:28px 0"><a href="{link}" style="background:#0b7a75;color:#fff;padding:12px 24px;border-radius:10px;text-decoration:none">{E(buttonArabic)} · {E(buttonEnglish)}</a></p>
              <p dir="ltr" style="font-size:12px;color:#3f5c5a;word-break:break-all">{link}</p>
            </div>
            """;
        return queue.Writer.TryWrite(new Message(address.Address, subject, html));
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        await foreach (var m in queue.Reader.ReadAllAsync(stop))
        {
            try
            {
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
                limit.CancelAfter(TimeSpan.FromSeconds(30));
                using var smtp = new SmtpClient(Host, config.GetValue("Email:Port", 587))
                {
                    EnableSsl = !LocalServer,
                    Credentials = LocalServer ? null : new NetworkCredential(Address, Password)
                };
                using var mail = new MailMessage { From = new MailAddress(Address!, "RAFIQ رفيق"), Subject = m.Subject, Body = m.Html, IsBodyHtml = true };
                mail.To.Add(m.To);
                await smtp.SendMailAsync(mail, limit.Token);
                log.LogInformation("Email sent: {Subject}", m.Subject);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            catch (Exception e)
            {
                log.LogError("Email was not sent ({Subject}): {Error}", m.Subject, e.InnerException?.Message ?? e.Message);
            }
        }
    }

    // Links use Email:SiteUrl or the address the site itself listens on, never the Host header of a request,
    // which a visitor could fake to receive someone else's password link.
    private string SiteUrl()
    {
        var url = config["Email:SiteUrl"];
        if (string.IsNullOrWhiteSpace(url))
        {
            var own = server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
            url = own.FirstOrDefault(a => a.StartsWith("https://")) ?? own.FirstOrDefault() ?? "http://localhost:5291";
        }
        return url.TrimEnd('/');
    }

    private static bool IsReserved(string host) =>
        new[] { ".test", ".example", ".invalid", ".localhost" }.Any(e => host.EndsWith(e, StringComparison.OrdinalIgnoreCase))
        || host.ToLowerInvariant() is "example.com" or "example.org" or "example.net";
}
