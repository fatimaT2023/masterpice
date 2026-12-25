using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

// The AI tools around a session (AiToolsService). Normal MVC actions that the pages call with the
// anti-forgery token (shared/ai-tools.js); each action checks the role and who may open the record.
public class AiToolsController(ApplicationDbContext db, AiToolsService tools, ConcernCoachService coach, NoteAdviceService advice, UserManager<ApplicationUser> userManager) : Controller
{
    // Parent: suggested questions for an upcoming appointment.
    [Authorize(Roles = AppRoles.Parent)]
    [HttpPost("/parent/ai/session-questions")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SessionQuestions([FromForm] string? bookingId, [FromForm] string? lang, CancellationToken ct)
    {
        var me = await userManager.GetUserAsync(User);
        return me == null ? Unauthorized() : Reply(await tools.SessionQuestionsAsync(me, bookingId, lang, ct));
    }

    // Parent: keep the (edited) questions with the appointment for the specialist.
    [Authorize(Roles = AppRoles.Parent)]
    [HttpPost("/parent/ai/save-questions")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveQuestions([FromForm] string? bookingId, [FromForm] string? text)
    {
        var me = await userManager.GetUserAsync(User);
        return me == null ? Unauthorized() : Reply(await tools.SaveQuestionsAsync(me, bookingId, text));
    }

    // Parent: a submitted report explained in plain words.
    [Authorize(Roles = AppRoles.Parent)]
    [HttpPost("/parent/ai/explain-report")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExplainReport([FromForm] string? reportId, [FromForm] string? lang, CancellationToken ct)
    {
        var me = await userManager.GetUserAsync(User);
        return me == null ? Unauthorized() : Reply(await tools.ExplainReportAsync(me, reportId, lang, ct));
    }

    // Parent, "I have a concern": understand the parent's words and ask one question. Nothing is saved here.
    [Authorize(Roles = AppRoles.Parent)]
    [HttpPost("/parent/ai/concern-listen")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConcernListen([FromForm] string? childId, [FromForm] string? text, [FromForm] string? lang, CancellationToken ct)
    {
        var me = await userManager.GetUserAsync(User);
        return me == null ? Unauthorized() : Reply(await coach.ListenAsync(me, childId, text, lang, ct));
    }

    // Parent, "I have a concern": the plan for this week. Nothing is saved here.
    [Authorize(Roles = AppRoles.Parent)]
    [HttpPost("/parent/ai/concern-plan")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConcernPlan([FromForm] string? childId, [FromForm] string? details, [FromForm] string? lang, CancellationToken ct)
    {
        var me = await userManager.GetUserAsync(User);
        return me == null ? Unauthorized() : Reply(await coach.PlanAsync(me, childId, details, lang, ct));
    }

    // Parent, growth journal: Rafiq's answer to a saved note. The answer is kept with the note.
    [Authorize(Roles = AppRoles.Parent)]
    [HttpPost("/parent/ai/note-reply")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> NoteReply([FromForm] string? noteId, [FromForm] string? lang, CancellationToken ct)
    {
        var me = await userManager.GetUserAsync(User);
        return me == null ? Unauthorized() : Reply(await advice.ReplyAsync(me, noteId, lang, ct));
    }

    // Specialist: quick notes to a draft report. Nothing is saved here.
    [Authorize(Roles = AppRoles.Specialist)]
    [HttpPost("/specialist/ai/report-draft")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReportDraft([FromForm] string? bookingId, [FromForm] string? notes, CancellationToken ct)
    {
        var me = await userManager.GetUserAsync(User);
        if (me == null) return Unauthorized();
        var specialist = await db.Specialists.FirstOrDefaultAsync(s => s.UserId == me.Id, ct);
        if (specialist is not { VerificationStatus: "approved" } || me.Status != "active") return StatusCode(StatusCodes.Status403Forbidden, "Not allowed.");
        return Reply(await tools.ReportDraftAsync(specialist, bookingId, notes, ct));
    }

    private IActionResult Reply(AiToolsService.Outcome result) =>
        result.Body != null ? Json(result.Body) : StatusCode(result.Status, result.Error);
}
