using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

public record TeamTalkRow(string Id, string Name, Words Specialty, string? Last, bool LastFromTeam, DateTime? At, int Unread);
/// <param name="About">The month of the statement this message talks about.</param>
public record TeamTalkLine(string Text, bool Mine, string Name, DateTime At, DateOnly? About);
/// <param name="Admin">The page of the administrator, with a list of the specialists. The specialist's page is one conversation.</param>
/// <param name="Statement">The statement the next message will be about.</param>
public record TeamTalkModel(bool Admin, List<TeamTalkRow> Rows, TeamTalkRow? Open, List<TeamTalkLine> Lines, StatementRef? Statement);
public record StatementRef(string Id, DateOnly Month);

/// <summary>Messages between a specialist and the RAFIQ team. Families' conversations are not here.</summary>
public class TeamTalkService(ApplicationDbContext db)
{
    private static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    public Task<int> NewForTeamAsync() => db.TeamMessages.Where(m => !m.FromTeam && m.ReadAt == null).Select(m => m.SpecialistId).Distinct().CountAsync();
    public Task<int> NewForSpecialistAsync(string userId) => db.TeamMessages.CountAsync(m => m.FromTeam && m.ReadAt == null && m.Specialist.UserId == userId);

    public async Task<TeamTalkModel> AdminAsync(string? who, string? statement)
    {
        var people = await db.Specialists.AsNoTracking().Where(s => s.VerificationStatus == "approved" || db.TeamMessages.Any(m => m.SpecialistId == s.SpecialistId))
            .Select(s => new
            {
                s.SpecialistId, s.ClientId, s.User.FullName, s.Specialty.NameEn, s.Specialty.NameAr, Unread = db.TeamMessages.Count(m => m.SpecialistId == s.SpecialistId && !m.FromTeam && m.ReadAt == null),
                Last = db.TeamMessages.Where(m => m.SpecialistId == s.SpecialistId).OrderByDescending(m => m.TeamMessageId).Select(m => new { m.Body, m.FromTeam, m.SentAt }).FirstOrDefault()
            }).ToListAsync();
        var rows = people.OrderByDescending(p => p.Last?.SentAt).ThenBy(p => p.FullName)
            .Select(p => (p.SpecialistId, Row: new TeamTalkRow(p.ClientId, p.FullName, new(p.NameEn, p.NameAr), p.Last?.Body, p.Last?.FromTeam == true, p.Last == null ? null : Local(p.Last.SentAt), p.Unread))).ToList();
        var open = who == null ? rows.FirstOrDefault() : rows.FirstOrDefault(r => r.Row.Id == who);
        return new(true, rows.Select(r => r.Row).ToList(), open.Row, open.Row == null ? [] : await LinesAsync(open.SpecialistId, true), open.Row == null ? null : await AboutAsync(open.SpecialistId, statement));
    }

    public async Task<TeamTalkModel> MineAsync(Specialist me, string? statement) =>
        new(false, [], new(me.ClientId, me.User.FullName, new("", ""), null, false, null, await NewForSpecialistAsync(me.UserId)), await LinesAsync(me.SpecialistId, false), await AboutAsync(me.SpecialistId, statement));

    private async Task<StatementRef?> AboutAsync(int specialistId, string? statement) => statement == null ? null
        : await db.PayoutStatements.Where(s => s.ClientId == statement && s.SpecialistId == specialistId).Select(s => new StatementRef(s.ClientId, s.Month)).FirstOrDefaultAsync();

    private async Task<List<TeamTalkLine>> LinesAsync(int specialistId, bool team)
    {
        var last = await db.TeamMessages.AsNoTracking().Where(m => m.SpecialistId == specialistId).OrderByDescending(m => m.TeamMessageId).Take(300)
            .Select(m => new { m.Body, m.FromTeam, m.User.FullName, m.SentAt, Month = m.PayoutStatement == null ? (DateOnly?)null : m.PayoutStatement.Month }).ToListAsync();
        last.Reverse();
        return last.Select(m => new TeamTalkLine(m.Body, m.FromTeam == team, m.FullName, Local(m.SentAt), m.Month)).ToList();
    }

    /// <summary>The other side's messages are read when the conversation is opened.</summary>
    public Task ReadAsync(string specialist, bool team)
    {
        var now = DateTime.UtcNow;
        return db.TeamMessages.Where(m => m.Specialist.ClientId == specialist && m.FromTeam != team && m.ReadAt == null).ExecuteUpdateAsync(m => m.SetProperty(x => x.ReadAt, now));
    }

    /// <summary>Saves one message. A specialist's message about a statement holds its transfer until the question is settled.</summary>
    public async Task<PayoutService.Result> SendAsync(ApplicationUser author, string? specialist, bool team, string? id, string? text, string? statement)
    {
        text = text?.ReplaceLineEndings("\n").Trim();
        if (text is not { Length: >= 1 and <= 2000 }) return new(false, new("Write a message, up to 2000 characters.", "اكتب رسالة، 2000 حرف كحد أقصى."));
        if (id is not { Length: >= 8 and <= 64 }) return new(false, new("The message could not be sent. Open the page again.", "تعذّر إرسال الرسالة. افتح الصفحة من جديد."));
        if (await db.Specialists.Where(s => s.ClientId == specialist).Select(s => (int?)s.SpecialistId).FirstOrDefaultAsync() is not { } to) return new(false, new("This specialist was not found.", "لم نجد هذا الأخصائي."));
        var about = statement == null ? null : await db.PayoutStatements.Where(s => s.ClientId == statement && s.SpecialistId == to).Select(s => (int?)s.PayoutStatementId).FirstOrDefaultAsync();
        if (!await db.TeamMessages.AnyAsync(m => m.ClientId == id))
        {
            db.TeamMessages.Add(new TeamMessage { ClientId = id, Body = text, FromTeam = team, SpecialistId = to, UserId = author.Id, PayoutStatementId = about });
            try { await db.SaveChangesAsync(); } catch (DbUpdateException) { return new(true, new("Sent.", "أُرسلت.")); }   // the same form, at the same moment
            if (!team && about != null)
            {
                var now = DateTime.UtcNow;
                await db.PayoutStatements.Where(s => s.PayoutStatementId == about && (s.Status == "ready" || s.Status == "failed")).ExecuteUpdateAsync(s => s.SetProperty(x => x.Answer, "question").SetProperty(x => x.AnsweredAt, now));
            }
        }
        return new(true, new("Sent.", "أُرسلت."));
    }
}
