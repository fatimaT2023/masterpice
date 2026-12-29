using System.Net;
using System.Net.Mail;
using System.Threading.Channels;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace MasterpieceMVC.Services;

// Sends the site's e-mails through SMTP (Gmail by default; settings: "Email" in appsettings.json).
// Email:Address and Email:AppPassword belong in user secrets, never in a file in the repository.
// Messages wait in a queue and are sent in the background, so a page never waits for the mail server.
public class EmailService(IConfiguration config, IServer server, IWebHostEnvironment site, ILogger<EmailService> log) : BackgroundService
{
    private sealed record Message(string To, string Subject, MailPage Page);
    private readonly Channel<Message> queue = Channel.CreateBounded<Message>(200);

    private string Host => config["Email:Host"] ?? "smtp.gmail.com";
    private string? Address => config["Email:Address"]?.Trim();
    private string? Password => config["Email:AppPassword"]?.Replace(" ", "");
    private bool LocalServer => Host is "localhost" or "127.0.0.1";   // a fake mail server, used by the tests

    public bool Ready => !string.IsNullOrEmpty(Address) && !string.IsNullOrEmpty(Password);

    // Bilingual message with one button. All text is encoded in MailPage, so names typed by users are safe to pass.
    // The subject is "Arabic · English", and each half is also the title of its part. Path starts with "/".
    // Returns false when the message was not queued.
    public bool Queue(string? to, string subject, string arabic, string english, string buttonArabic, string buttonEnglish, string path,
        Words? note = null, bool picture = false, params (Words Label, Words Value)[] facts) =>
        Reach(to) is { } address && queue.Writer.TryWrite(new Message(address, subject, Page(subject, arabic, english, buttonArabic, buttonEnglish, path, note, picture, facts)));

    /// <summary>Sends now and waits for the mail server's answer, when someone in the team needs to know it left. False: it did not.</summary>
    public async Task<bool> SendNowAsync(string? to, string subject, string arabic, string english, string buttonArabic, string buttonEnglish, string path, Words? note = null) =>
        Reach(to) is { } address && await DeliverAsync(new(address, subject, Page(subject, arabic, english, buttonArabic, buttonEnglish, path, note, false, [])), CancellationToken.None);

    /// <summary>The same, for a message a person of the team wrote.</summary>
    public async Task<bool> SendLetterAsync(string? to, string subject, string text) =>
        Reach(to) is { } address && await DeliverAsync(new(address, subject, MailPage.Letter(subject, text)), CancellationToken.None);

    // Demo and test accounts have no real mailbox.
    private string? Reach(string? to) => Ready && MailAddress.TryCreate(to, out var address) && (LocalServer || !IsReserved(address.Host)) ? address.Address : null;

    private MailPage Page(string subject, string arabic, string english, string buttonArabic, string buttonEnglish, string path, Words? note, bool picture, (Words, Words)[] facts)
    {
        var titles = subject.Split(" · ");
        return MailPage.Bilingual(new(titles[^1], titles[0]), new(english, arabic), new(buttonEnglish, buttonArabic), SiteUrl() + path, note, picture, facts);
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        await foreach (var m in queue.Reader.ReadAllAsync(stop))
        {
            try { await DeliverAsync(m, stop); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
        }
    }

    private async Task<bool> DeliverAsync(Message m, CancellationToken stop)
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
            using var mail = new MailMessage { From = new MailAddress(Address!, "RAFIQ رفيق"), Subject = m.Subject };
            m.Page.WriteTo(mail, Path.Combine(site.WebRootPath, "shared", "mail"));
            mail.To.Add(m.To);
            await smtp.SendMailAsync(mail, limit.Token);
            log.LogInformation("Email sent: {Subject}", m.Subject);
            return true;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { throw; }
        catch (Exception e)
        {
            log.LogError("Email was not sent ({Subject}): {Error}", m.Subject, e.InnerException?.Message ?? e.Message);
            return false;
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
