using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// Help-center requests ("rafiqSupportTickets" in the page scripts; shared/support-api.js).
// The owner, the requester's role, every author and every time are set here from the signed-in account,
// never from what the browser sends. A requester sees and answers only their own requests; the admin sees all.
// Visitors who are not signed in use the public WhatsApp link instead.
public partial class SupportService(ApplicationDbContext db, NotificationService notices, EmailService email)
{
    public static readonly string[] Categories = ["account", "booking", "profile", "technical", "other"];
    public static readonly string[] Statuses = ["new", "in_progress", "resolved"];
    public const int MaxOpenPerDay = 5, MaxMessages = 200;

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$")]
    private static partial Regex EmailPattern();

    public record Result(int Status, string? Message, JsonObject? Ticket = null)
    {
        public static Result Bad(string m) => new(400, m);
        public static readonly Result Missing = new(404, "This request is not available.");
    }

    private static string Stamp(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc).ToString("o");

    private IQueryable<SupportTicket> Query() => db.SupportTickets.Include(t => t.TicketMessages);

    public static JsonObject ToClient(SupportTicket t) => new()
    {
        ["id"] = t.ClientId ?? "t" + t.TicketId,
        ["ownerId"] = t.UserId,
        ["requesterRole"] = t.RequesterRole,
        ["name"] = t.Name,
        ["email"] = t.Email,
        ["subject"] = t.Subject,
        ["category"] = t.Category,
        ["status"] = t.Status,
        ["createdAt"] = Stamp(t.CreatedAt),
        ["updatedAt"] = Stamp(t.UpdatedAt),
        ["messages"] = new JsonArray(t.TicketMessages.OrderBy(m => m.CreatedAt).ThenBy(m => m.TicketMessageId).Select(m => (JsonNode)new JsonObject
        {
            ["id"] = "tm" + m.TicketMessageId, ["authorRole"] = m.AuthorRole, ["body"] = m.Body, ["createdAt"] = Stamp(m.CreatedAt)
        }).ToArray())
    };

    // Newest activity first, as the pages expect.
    public async Task<JsonArray> ListAsync(string? ownerId)
    {
        var q = Query().AsNoTracking();
        if (ownerId != null) q = q.Where(t => t.UserId == ownerId);
        var list = await q.OrderByDescending(t => t.UpdatedAt).Take(500).ToListAsync();
        return new JsonArray(list.Select(t => (JsonNode)ToClient(t)).ToArray());
    }

    public async Task FillAsync(Dictionary<string, string?> data, string? ownerId) =>
        data["rafiqSupportTickets"] = (await ListAsync(ownerId)).ToJsonString();

    private Task<SupportTicket?> FindAsync(string? id) =>
        string.IsNullOrEmpty(id) || id.Length > 64 ? Task.FromResult<SupportTicket?>(null)
            : Query().FirstOrDefaultAsync(t => t.ClientId == id);

    private static string? Text(string? value, int max) =>
        value?.Trim() is { Length: > 0 } t && t.Length <= max ? t : null;

    public async Task<Result> CreateAsync(ApplicationUser me, string role, string? name, string? email, string? category, string? subject, string? message)
    {
        name = Text(name, 100); email = Text(email, 254); subject = Text(subject, 150); message = Text(message, 4000);
        if (name == null || email == null || subject == null || message == null) return Result.Bad("Please complete all fields within their limits.");
        if (!EmailPattern().IsMatch(email)) return Result.Bad("Please enter a valid email address.");
        if (category == null || !Categories.Contains(category)) return Result.Bad("Choose a category.");
        var since = DateTime.UtcNow.AddDays(-1);
        if (await db.SupportTickets.CountAsync(t => t.UserId == me.Id && t.CreatedAt >= since) >= MaxOpenPerDay)
            return new Result(429, "You have sent several requests today. Please wait for a reply or add to an existing request.");

        var now = DateTime.UtcNow;
        var ticket = new SupportTicket
        {
            ClientId = "ticket_" + Guid.NewGuid().ToString("N"), UserId = me.Id, RequesterRole = role, Name = name, Email = email,
            Category = category, Subject = subject, Status = "new", CreatedAt = now, UpdatedAt = now
        };
        ticket.TicketMessages.Add(new TicketMessage { Body = message, UserId = me.Id, AuthorRole = role, CreatedAt = now });
        db.SupportTickets.Add(ticket);
        await db.SaveChangesAsync();
        return new Result(200, null, ToClient(ticket));
    }

    // asAdmin: the support team answers any request; otherwise only the owner may add to their own request.
    public async Task<Result> ReplyAsync(ApplicationUser me, string role, string? id, string? body, bool asAdmin)
    {
        body = Text(body, 4000);
        if (body == null) return Result.Bad("Please write a reply (up to 4000 characters).");
        var ticket = await FindAsync(id);
        if (ticket == null || (!asAdmin && ticket.UserId != me.Id)) return Result.Missing;
        if (ticket.TicketMessages.Count >= MaxMessages) return Result.Bad("This request has too many messages. Please open a new request.");

        var now = DateTime.UtcNow;
        ticket.TicketMessages.Add(new TicketMessage { Body = body, UserId = me.Id, AuthorRole = asAdmin ? "admin" : role, CreatedAt = now });
        ticket.UpdatedAt = now;
        if (asAdmin && ticket.Status == "new") ticket.Status = "in_progress";
        await db.SaveChangesAsync();
        if (asAdmin)
        {
            await NotifyAsync(ticket, "Reply from RAFIQ support", "The support team replied to your request: " + ticket.Subject);
            // The answer itself stays on the site; the email only says that it is there.
            var to = await db.Users.Where(u => u.Id == ticket.UserId && u.Status == "active").Select(u => u.Email).FirstOrDefaultAsync();
            email.Queue(to, "ردّ من فريق رفيق · RAFIQ support replied", $"ردّ فريق الدعم على طلبك: {ticket.Subject}", $"The support team replied to your request: {ticket.Subject}",
                "افتح الردّ", "Read the reply", "/Public/HelpCenter?from=" + (ticket.RequesterRole == "specialist" ? "specialist" : "parent"));
        }
        return new Result(200, null, ToClient(ticket));
    }

    public async Task<Result> StatusAsync(string? id, string? status)
    {
        if (status == null || !Statuses.Contains(status)) return Result.Bad("Invalid request status.");
        var ticket = await FindAsync(id);
        if (ticket == null) return Result.Missing;
        if (ticket.Status != status)
        {
            ticket.Status = status;
            ticket.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            if (status == "resolved") await NotifyAsync(ticket, "Support request resolved", "Your request was marked as resolved: " + ticket.Subject);
        }
        return new Result(200, null, ToClient(ticket));
    }

    // Parents see support notices with their other notifications (specialists have no notification list yet).
    private Task NotifyAsync(SupportTicket ticket, string title, string message) =>
        ticket.RequesterRole == "parent"
            ? notices.ForUserAsync(ticket.UserId, "support", title, message, "../Public/HelpCenter?from=parent")
            : Task.CompletedTask;
}
