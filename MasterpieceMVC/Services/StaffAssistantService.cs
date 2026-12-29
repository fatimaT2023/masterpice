using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// "Rafiq assistant" for administrators and specialists.
//  1. The model only reads the question and picks one intent from a fixed list (plus the name, date or text mentioned).
//     It never receives families, children, payments or tickets: those are read here and written into the answer here.
//  2. A question about data is answered from the database, limited to what this person may see.
//  3. An action is never run here. The answer holds a card that names the exact record; after the person confirms it,
//     the page calls the same POST action the normal pages use, with all of its role checks and rules.
// Without any model (no key, no Ollama), a few keywords and the ready questions still work.
public partial class StaffAssistantService(ApplicationDbContext db, BookingService bookings, SpecialistDirectory directory,
    AiAssistantService assistant, AiModelClient models)
{
    public const int MaxQuestion = 1000, QuestionsPerHour = 60;
    private const int Shown = 6;
    private const string AskedSource = "staff-question", RecordSource = "staff-record", ModelSource = "staff-model";

    // One button of a card. Fields are posted to Path as they are; Input is a text the person writes or edits first
    // (Json = dotted place inside the "json" field, Field = its own form field).
    public record InputBox(string Label, string Value, int Min, string? Json = null, string? Field = null);
    public record CardAction(string Label, string Path, Dictionary<string, string> Fields, string Done, bool Danger = false, InputBox? Input = null);
    public record Card(string Title, string Detail, List<CardAction> Actions);
    public record Link(string Label, string Href);
    public record Answer(int Status, string Text, List<Card>? Cards = null, List<Link>? Links = null, string Source = RecordSource);

    private record Request(string Intent, string Who, string Who2, string Date, string Time, string Text, string Reply, bool Ar)
    {
        public string T(string en, string ar) => Ar ? ar : en;
    }

    private static readonly (string Intent, string Means)[] SpecialistIntents =
    [
        ("today", "today's appointments"), ("upcoming", "next appointments, the schedule, a client's next appointment"),
        ("requests", "appointment requests waiting for an answer"), ("unanswered", "family messages waiting for a reply"),
        ("reports_due", "completed sessions that still need a report"), ("earnings", "earnings, payouts, money"),
        ("accept", "ACTION: accept a request"), ("decline", "ACTION: decline or refuse a request"),
        ("propose", "ACTION: propose another date/time or reschedule an appointment"), ("complete", "ACTION: mark a session as completed"),
        ("open", "go to or find a page"), ("talk", "anything else: greeting, how something works, general professional question")
    ];
    private static readonly (string Intent, string Means)[] AdminIntents =
    [
        ("overview", "what needs attention, platform numbers, how many users"), ("pending_specialists", "specialists waiting for approval, approve or reject a specialist"),
        ("tickets", "open support requests"), ("refunds", "refunds that are due"), ("payouts", "monthly transfers due to specialists"),
        ("revenue", "revenue, income, commission earned"), ("today", "today's appointments"), ("find_person", "look up a user or specialist"),
        ("payout", "send the monthly transfers to specialists"), ("refund", "ACTION: mark a refund as done"),
        ("suspend", "ACTION: suspend a specialist"), ("reactivate", "ACTION: reactivate a suspended specialist"),
        ("activate_account", "ACTION: activate a deactivated user account"), ("deactivate_account", "ACTION: deactivate a user account"),
        ("commission", "ACTION: change the commission percentage"), ("ticket_reply", "ACTION: reply to a support request"),
        ("ticket_resolve", "ACTION: close or resolve a support request"),
        ("open", "go to or find a page"), ("talk", "anything else: greeting, how something works, general question")
    ];

    private static readonly (string Key, string En, string Ar)[] SpecialistPages =
    [
        ("specialist-dashboard", "Dashboard", "الرئيسية"), ("specialist-bookings", "Appointments", "المواعيد"), ("schedule", "Schedule", "الجدول"),
        ("availability", "Working hours", "أوقات العمل"), ("clients", "Past sessions", "الجلسات السابقة"), ("messages", "Messages", "الرسائل"),
        ("earnings", "Earnings", "الأرباح"), ("profile", "Profile", "الملف المهني"), ("specialist-settings", "Settings", "الإعدادات")
    ];
    private static readonly (string Key, string En, string Ar)[] AdminPages =
    [
        ("admin-dashboard", "Dashboard", "الرئيسية"), ("specialist-approvals", "Specialist approvals", "طلبات المختصين"),
        ("specialists-management", "Specialists", "المختصون"), ("users-management", "Users", "المستخدمون"), ("bookings-management", "Bookings", "الحجوزات"),
        ("billing-management", "Billing", "الفواتير"), ("support-requests", "Support requests", "طلبات الدعم"), ("reports-analytics", "Analytics", "التحليلات"),
        ("ai-governance", "AI governance", "إدارة الذكاء الاصطناعي"), ("content-management", "Content", "المحتوى"), ("admin-settings", "Settings", "الإعدادات")
    ];

    // ---------- asking ----------

    public async Task<Answer> AskAsync(ApplicationUser me, bool admin, string? question, string? intent, string? lang, CancellationToken cancel)
    {
        var text = (question ?? "").Trim();
        if (text.Length is 0 or > MaxQuestion) return new Answer(400, "Write a question of up to 1000 characters.");
        var intents = admin ? AdminIntents : SpecialistIntents;
        var ready = intents.Any(i => i.Intent == intent);
        var arabic = ready ? lang == "ar" : AiAssistantService.IsArabic(text);

        Request request;
        var source = RecordSource;
        if (ready) request = new Request(intent!, "", "", "", "", "", "", arabic);   // a ready question: no model needed
        else
        {
            var since = DateTime.UtcNow.AddHours(-1);
            if (await db.AiChatMessages.CountAsync(m => m.UserId == me.Id && m.Source == AskedSource && m.CreatedAt >= since, cancel) >= QuestionsPerHour)
                return new Answer(429, arabic ? "سألتوا أسئلة كثيرة هالساعة. جرّبوا بعد شوي، أو استخدموا الأسئلة الجاهزة." : "That is a lot of questions this hour. Try again later, or use the ready questions.");
            request = await UnderstandAsync(me, admin, text, arabic, cancel);
            if (request.Intent == "talk") source = ModelSource;
        }

        var answer = admin ? await AdminAsync(request) : await SpecialistAsync(me, request);
        answer = answer with { Source = source };
        Store(me, "user", text, ready ? RecordSource : AskedSource);
        Store(me, "ai", answer.Text, source);
        await db.SaveChangesAsync(CancellationToken.None);
        return answer;
    }

    private async Task<Request> UnderstandAsync(ApplicationUser me, bool admin, string text, bool arabic, CancellationToken cancel)
    {
        var intents = admin ? AdminIntents : SpecialistIntents;
        var pages = admin ? AdminPages : SpecialistPages;
        var now = AiAssistantService.JordanNow();
        var system = $"""
            You are the assistant of a RAFIQ {(admin ? "platform administrator" : "child-development specialist")} (RAFIQ: a child development platform in Jordan).
            Read the last message (Jordanian Arabic or English) and pick the one intent that fits:
            {string.Join("\n", intents.Select(i => "- " + i.Intent + ": " + i.Means))}
            The site itself finds the records and shows a confirmation for every ACTION. You never see records and never carry out anything.
            Fields:
            - who: the person, child or subject the message names, exactly as written there; otherwise "".
            - who2: the same name in the other script (سامي → Sami, Lina → لينا); otherwise "".
            - date: yyyy-MM-dd and time: HH:mm (24h), only when the message gives them; otherwise "". Now it is {now.ToString("dddd yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}. Working hours are daytime: "at 4" means 16:00.
            - text: what the message adds to the action, without the name: the reason ("... because he is late" → "he is late"), the note, the reply to send,
              or the new number. For "open", the page key. Otherwise "".
              Page keys: {string.Join(", ", pages.Select(p => p.Key))}.
            - reply: only for "talk", otherwise "".
            Rules for reply: {(arabic ? "simple Jordanian Arabic, address the person in the plural" : "English")}, plain text, at most 80 words.
            Never state any number, name, appointment or payment, and never say that something was done. No diagnosis and no medicine doses.
            If you do not know how a RAFIQ feature works, say so. A question that only asks how to do an action is "talk", not the action.
            How RAFIQ works: a family requests an appointment, the specialist accepts, declines or proposes another time, the family pays after
            acceptance, the specialist completes the session and writes the report, then the administrator records the transfer to the specialist.
            A new specialist is approved on the Specialist approvals page after a four-item check.
            {await assistant.KnowledgeAsync(admin ? "admin" : "specialist")}
            """;
        var fields = new JsonObject { ["intent"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(intents.Select(i => (JsonNode)i.Intent).ToArray()) } };
        foreach (var name in new[] { "who", "who2", "date", "time", "text", "reply" }) fields[name] = new JsonObject { ["type"] = "string" };
        var schema = new JsonObject
        {
            ["type"] = "object", ["properties"] = fields,
            ["required"] = new JsonArray(fields.Select(f => (JsonNode)f.Key).ToArray())
        };

        // Earlier turns help with "and tomorrow?"; answers that hold records are replaced, so records never reach the model.
        var earlier = await db.AiChatMessages.AsNoTracking()
            .Where(m => m.UserId == me.Id && m.ChildId == null && m.Content != "" && (m.Source == AskedSource || m.Source == RecordSource || m.Source == ModelSource))
            .OrderByDescending(m => m.AiMessageId).Take(6).ToListAsync(cancel);
        earlier.Reverse();
        var messages = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = system } };
        foreach (var m in earlier)
            messages.Add(new JsonObject
            {
                ["role"] = m.Sender == "user" ? "user" : "assistant",
                ["content"] = m.Sender == "ai" && m.Source != ModelSource ? "(The site showed the answer.)" : m.Content
            });
        messages.Add(new JsonObject { ["role"] = "user", ["content"] = text });

        var (raw, _) = await models.AskAsync(messages, schema, 350, 0.1, cancel);
        var o = raw == null ? null : JsonNode.Parse(raw) as JsonObject;
        string Get(string key) => o?[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
        var intent = Get("intent");
        if (!intents.Any(i => i.Intent == intent)) return new Request(Keyword(admin, text), "", "", "", "", "", "", arabic);
        return new Request(intent, Get("who"), Get("who2"), Get("date"), Get("time"), Get("text"), Get("reply").Replace("**", ""), arabic);
    }

    // When no model answers: a few clear words, otherwise "talk" with a list of what can be asked.
    private static string Keyword(bool admin, string text)
    {
        var q = Fold(text);
        bool Has(params string[] words) => words.Any(q.Contains);
        if (admin)
            return Has("refund", "استرجاع", "استرداد") ? "refunds" : Has("payout", "transfer", "تحويل", "حواله") ? "payouts"
                : Has("ticket", "support", "دعم") ? "tickets" : Has("approv", "pending", "موافقه", "اعتماد") ? "pending_specialists"
                : Has("revenue", "income", "ايراد", "دخل", "ارباح") ? "revenue" : Has("today", "اليوم") ? "today"
                : Has("overview", "attention", "ملخص") ? "overview" : "talk";
        return Has("request", "طلب") ? "requests" : Has("message", "رسا") ? "unanswered" : Has("report", "تقرير", "تقارير") ? "reports_due"
            : Has("earning", "money", "ارباح", "مصاري", "دخل") ? "earnings" : Has("today", "اليوم") ? "today"
            : Has("appointment", "schedule", "موعد", "مواعيد", "جدول") ? "upcoming" : "talk";
    }

    // ---------- specialist ----------

    private async Task<Answer> SpecialistAsync(ApplicationUser me, Request r)
    {
        var s = await db.Specialists.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == me.Id);
        if (r.Intent == "talk") return Talk(r, false);
        if (r.Intent == "open") return Open(r, SpecialistPages, "specialist");
        if (s is not { VerificationStatus: "approved" })
            return Say(r.T("Your profile is not approved yet, so there are no appointments to work with. You can follow its status on your profile page.",
                "ملفكم لسا ما انعتمد، فما في مواعيد نشتغل عليها. تابعوا حالته من صفحة الملف المهني."), Page(r, SpecialistPages, "specialist", "profile"));

        var mine = bookings.Query().AsNoTracking().Include(b => b.Report).Where(b => b.SpecialistId == s.SpecialistId);
        var now = AiAssistantService.JordanNow();
        var (today, time) = (DateOnly.FromDateTime(now), TimeOnly.FromDateTime(now));
        var appointments = Page(r, SpecialistPages, "specialist", "specialist-bookings");

        switch (r.Intent)
        {
            case "today":
            {
                var list = await mine.Where(b => b.SessionDate == today && b.Status != BookingService.Cancelled).OrderBy(b => b.SessionTime).ToListAsync();
                return list.Count == 0 ? Say(r.T("You have no appointments today.", "ما عندكم مواعيد اليوم."), appointments)
                    : Say(r.T($"Today you have {list.Count}:", $"عندكم اليوم {list.Count}:") + Lines(list.Select(b => Clock(b.SessionTime, r) + " — " + b.Child.Name + " · " + StatusText(b, r))), appointments);
            }
            case "upcoming":
            {
                var list = await mine.Where(b => BookingService.Live.Contains(b.Status) && (b.SessionDate > today || (b.SessionDate == today && b.SessionTime >= time)))
                    .OrderBy(b => b.SessionDate).ThenBy(b => b.SessionTime).ToListAsync();
                var (found, note) = Match(list, r, b => b.Child.Name + " " + b.User?.FullName);
                return list.Count == 0 ? Say(r.T("You have no upcoming appointments.", "ما عندكم مواعيد جاية."), appointments)
                    : Say(note + r.T("Your next appointments:", "مواعيدكم الجاية:") + Lines(found.Take(Shown).Select(b => Day(b.SessionDate, r) + " " + Clock(b.SessionTime, r) + " — " + b.Child.Name + " · " + StatusText(b, r))) + More(found.Count, r), appointments);
            }
            case "requests" or "accept" or "decline":
            {
                var list = await mine.Where(b => b.Status == BookingService.Requested).OrderBy(b => b.SessionDate).ThenBy(b => b.SessionTime).ToListAsync();
                if (list.Count == 0) return Say(r.T("There are no requests waiting for you.", "ما في طلبات بانتظار ردكم."), appointments);
                var (found, note) = Match(list, r, b => b.Child.Name);
                if (found.Count == 0) return NoMatch(r, appointments);
                return new Answer(200, note + (r.Intent == "requests" ? r.T($"{list.Count} waiting for your answer:", $"{list.Count} بانتظار ردكم:") : r.T("Check the request, then confirm:", "تأكدوا من الطلب وبعدها أكّدوا:")) + More(found.Count, r),
                    found.Take(Shown).Select(b =>
                    {
                        var actions = new List<CardAction>();
                        if (r.Intent != "decline") actions.Add(BookingAction(b, r.T("Accept", "قبول"), new JsonObject { ["status"] = BookingService.Confirmed },
                            r.T($"Accepted {b.Child.Name}'s request. The family was notified.", $"انقبل طلب {b.Child.Name}، ووصل إشعار للعائلة.")));
                        if (r.Intent != "accept") actions.Add(BookingAction(b, r.T("Decline", "رفض"), new JsonObject { ["status"] = BookingService.Cancelled },
                            r.T($"Declined {b.Child.Name}'s request. The family was notified.", $"انرفض طلب {b.Child.Name}، ووصل إشعار للعائلة."), true,
                            new InputBox(r.T("Reason (optional)", "السبب (اختياري)"), r.Text, 0, Json: "declineReason")));
                        return new Card(b.Child.Name, BookingLine(b, r) + (string.IsNullOrEmpty(b.Reason) ? "" : "\n" + b.Reason), actions);
                    }).ToList(), [appointments]);
            }
            case "propose":
            {
                if (!DateOnly.TryParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) || !BookingService.TryTime(r.Time, out var at))
                    return Say(r.T("Tell me the new day and hour too, for example: propose Sunday at 4 pm for Sami.", "احكولي كمان اليوم والساعة الجداد، مثلًا: اقترح الأحد الساعة 4 لسامي."), appointments);
                var list = await mine.Where(b => b.Status == BookingService.Requested || (b.Status == BookingService.Confirmed && b.SessionDate >= today))
                    .OrderBy(b => b.SessionDate).ThenBy(b => b.SessionTime).ToListAsync();
                if (list.Count == 0) return Say(r.T("There is no appointment that can be moved.", "ما في موعد بينفع يتغيّر وقته."), appointments);
                var (found, note) = Match(list, r, b => b.Child.Name);
                if (found.Count == 0) return NoMatch(r, appointments);
                var when = Day(day, r) + " " + Clock(at, r);
                return new Answer(200, note + r.T($"Propose {when}? The family decides whether to accept.", $"نقترح {when}؟ القرار بيضل للعائلة."),
                    found.Take(Shown).Select(b => new Card(b.Child.Name, BookingLine(b, r) + "\n→ " + when,
                    [
                        BookingAction(b, r.T("Propose this time", "اقتراح هالوقت"), new JsonObject
                            {
                                ["status"] = BookingService.Proposed,
                                ["proposal"] = new JsonObject { ["date"] = BookingService.DateText(day), ["time"] = BookingService.TimeText(at) }
                            }, r.T($"The new time was sent to {b.Child.Name}'s family.", $"انبعت الوقت الجديد لعائلة {b.Child.Name}."), false,
                            new InputBox(r.T("Note to the family (optional)", "ملاحظة للعائلة (اختياري)"), r.Text, 0, Json: "proposal.note"))
                    ])).ToList(), [appointments]);
            }
            case "complete":
            {
                var list = (await mine.Where(b => b.Status == BookingService.Confirmed && (b.SessionDate < today || (b.SessionDate == today && b.SessionTime <= time)))
                    .OrderByDescending(b => b.SessionDate).ToListAsync()).Where(b => b.Payments.Any(p => p.Status == "paid")).ToList();
                if (list.Count == 0) return Say(r.T("No session can be completed now. It has to be paid and its time has to have started.", "ما في جلسة بتنفع تنتهي هلّق. لازم تكون مدفوعة ووقتها بلّش."), appointments);
                var (found, note) = Match(list, r, b => b.Child.Name);
                if (found.Count == 0) return NoMatch(r, appointments);
                return new Answer(200, note + r.T("Check the session, then confirm:", "تأكدوا من الجلسة وبعدها أكّدوا:"),
                    found.Take(Shown).Select(b => new Card(b.Child.Name, BookingLine(b, r),
                    [
                        BookingAction(b, r.T("Mark as completed", "الجلسة خلصت"), new JsonObject { ["status"] = BookingService.Completed },
                            r.T($"{b.Child.Name}'s session is completed. The report is the next step.", $"انتهت جلسة {b.Child.Name}. الخطوة الجاية هي التقرير."))
                    ])).ToList(), [appointments]);
            }
            case "reports_due":
            {
                var list = await mine.Where(b => b.Status == BookingService.Completed && (b.Report == null || b.Report.SubmittedAt == null)).OrderBy(b => b.SessionDate).ToListAsync();
                return list.Count == 0 ? Say(r.T("All your reports are sent.", "كل تقاريركم مبعوتة."), appointments)
                    : Say(r.T("Sessions without a report yet:", "جلسات لسا بدون تقرير:") + Lines(list.Take(Shown).Select(b => b.Child.Name + " — " + Day(b.SessionDate, r))) + More(list.Count, r), appointments);
            }
            case "unanswered":
            {
                var list = (await db.Conversations.AsNoTracking().Where(c => c.SpecialistId == s.SpecialistId && c.Messages.Any())
                    .Select(c => new { c.Child.Name, Last = c.Messages.OrderByDescending(m => m.SentAt).ThenByDescending(m => m.MessageId).First().UserId }).ToListAsync())
                    .Where(c => c.Last != me.Id).Select(c => c.Name).ToList();
                var page = Page(r, SpecialistPages, "specialist", "messages");
                return list.Count == 0 ? Say(r.T("No family is waiting for a reply.", "ما في عائلة بتستنى رد."), page)
                    : Say(r.T("Families waiting for your reply:", "عائلات بتستنى ردكم:") + Lines(list.Take(Shown)) + More(list.Count, r), page);
            }
            default:   // earnings
            {
                var paid = await db.Payments.AsNoTracking().Where(p => p.Booking != null && p.Booking.SpecialistId == s.SpecialistId && p.Status == "paid")
                    .Select(p => new { p.PayoutStatus, p.SpecialistNet }).ToListAsync();
                string Sum(string status) => Money(paid.Where(p => p.PayoutStatus == status).Sum(p => p.SpecialistNet), r);
                return Say(r.T("Your share after commission:", "حصتكم بعد العمولة:") + Lines(
                [
                    r.T("Held until the session is completed: ", "محجوز لحد ما تخلص الجلسة: ") + Sum("held"),
                    r.T("Due to you: ", "مستحق إلكم: ") + Sum("pending"),
                    r.T("Transferred: ", "تحوّل إلكم: ") + Sum("transferred")
                ]), Page(r, SpecialistPages, "specialist", "earnings"));
            }
        }
    }

    private static CardAction BookingAction(Booking b, string label, JsonObject change, string done, bool danger = false, InputBox? input = null)
    {
        change["id"] = b.ClientId;
        return new CardAction(label, "/specialist/data/booking", new() { ["json"] = change.ToJsonString() }, done, danger, input);
    }

    // ---------- administrator ----------

    private async Task<Answer> AdminAsync(Request r)
    {
        Link P(string key) => Page(r, AdminPages, "admin", key);
        switch (r.Intent)
        {
            case "talk": return Talk(r, true);
            case "open": return Open(r, AdminPages, "admin");
            case "overview":
            {
                var waiting = await db.Specialists.CountAsync(s => s.VerificationStatus == "pending");
                var tickets = await db.SupportTickets.CountAsync(t => t.Status != "resolved");
                var refunds = await db.Payments.CountAsync(p => p.Status == "refund_pending");
                var payouts = await db.PayoutStatements.CountAsync(s => s.Status == "ready" || s.Status == "failed");
                var links = new List<Link>();
                if (waiting > 0) links.Add(P("specialist-approvals"));
                if (tickets > 0) links.Add(P("support-requests"));
                if (refunds + payouts > 0) links.Add(P("billing-management"));
                return new Answer(200, (waiting + tickets + refunds + payouts == 0 ? r.T("Nothing is waiting for you.", "ما في إشي بيستناكم.") : r.T("Waiting for you:", "بيستناكم:")) + Lines(
                [
                    r.T("Specialists to review: ", "مختصون للمراجعة: ") + waiting, r.T("Open support requests: ", "طلبات دعم مفتوحة: ") + tickets,
                    r.T("Refunds due: ", "استرجاعات مستحقة: ") + refunds, r.T("Specialist transfers due: ", "تحويلات مستحقة للمختصين: ") + payouts
                ]) + "\n\n" + r.T("The platform:", "المنصة:") + Lines(
                [
                    r.T("Accounts: ", "الحسابات: ") + await db.Users.CountAsync(), r.T("Children: ", "الأطفال: ") + await db.Children.CountAsync(c => c.ArchivedAt == null),
                    r.T("Approved specialists: ", "مختصون معتمدون: ") + await db.Specialists.CountAsync(s => s.VerificationStatus == "approved")
                ]), Links: links);
            }
            case "pending_specialists":
            {
                var list = await db.Specialists.AsNoTracking().Where(s => s.VerificationStatus == "pending").OrderBy(s => s.CreatedAt)
                    .Select(s => new { s.User.FullName, s.Specialty.NameEn, s.Specialty.NameAr }).ToListAsync();
                return list.Count == 0 ? Say(r.T("No specialist is waiting for approval.", "ما في مختصين بانتظار الاعتماد."), P("specialist-approvals"))
                    : Say(r.T("Waiting for approval:", "بانتظار الاعتماد:") + Lines(list.Take(Shown).Select(s => s.FullName + " — " + r.T(s.NameEn, s.NameAr))) + More(list.Count, r) +
                        "\n\n" + r.T("Approval needs the documents and the four checks, so it is done on the approvals page.", "الاعتماد بدو مراجعة الوثائق والبنود الأربعة، فبيصير من صفحة الطلبات."), P("specialist-approvals"));
            }
            case "today":
            {
                var day = DateOnly.FromDateTime(AiAssistantService.JordanNow());
                var list = await bookings.Query().AsNoTracking().Where(b => b.SessionDate == day && b.Status != BookingService.Cancelled).OrderBy(b => b.SessionTime).ToListAsync();
                return list.Count == 0 ? Say(r.T("There are no appointments today.", "ما في مواعيد اليوم."), P("bookings-management"))
                    : Say(r.T($"{list.Count} today:", $"{list.Count} اليوم:") + Lines(list.Take(Shown).Select(b => Clock(b.SessionTime, r) + " — " + b.Specialist.User.FullName + " · " + b.Child.Name + " · " + StatusText(b, r))) + More(list.Count, r), P("bookings-management"));
            }
            case "revenue":
            {
                var now = AiAssistantService.JordanNow();
                var from = DateTime.UtcNow - (now - new DateTime(now.Year, now.Month, 1));
                var paid = await db.Payments.AsNoTracking().Where(p => p.Status == "paid" && p.PaidAt >= from)
                    .Select(p => new { p.SubscriptionId, p.Amount, p.Commission }).ToListAsync();
                decimal plans = paid.Where(p => p.SubscriptionId != null).Sum(p => p.Amount), fees = paid.Sum(p => p.Commission);
                return Say(r.T("Recorded this month:", "المسجّل هالشهر:") + Lines(
                [
                    r.T("Plus subscriptions: ", "اشتراكات Plus: ") + Money(plans, r), r.T("Commission from sessions: ", "عمولة الجلسات: ") + Money(fees, r),
                    r.T("RAFIQ total: ", "مجموع رفيق: ") + Money(plans + fees, r)
                ]), P("billing-management"));
            }
            case "find_person":
            {
                if (r.Who == "") return Say(r.T("Who are you looking for? Write a name or an e-mail.", "على مين بتدوروا؟ اكتبوا اسم أو إيميل."), P("users-management"));
                var list = await PeopleAsync(r);
                return list.Count == 0 ? Say(r.T($"No account matches “{r.Who}”. Try the e-mail or the name as it was registered.", $"ما في حساب مطابق لـ «{r.Who}». جرّبوا الإيميل أو الاسم متل ما انسجّل."), P("users-management"))
                    : Say(r.T("I found:", "لقيت:") + Lines(list.Take(Shown).Select(u => u.FullName + " — " + u.Email + " · " + r.T(u.Status == "inactive" ? "inactive" : "active", u.Status == "inactive" ? "موقوف" : "فعّال"))) + More(list.Count, r), P("users-management"));
            }
            case "payouts" or "payout":
            {
                var due = await db.PayoutStatements.AsNoTracking().Where(s => s.Status == "ready" || s.Status == "failed").OrderBy(s => s.Month).Select(s => new { s.Specialist.User.FullName, s.Amount }).ToListAsync();
                return due.Count == 0 ? Say(r.T("No monthly transfer is waiting for you.", "ما في تحويلات شهرية بتستناكم."), P("billing-management"))
                    : Say(r.T("Monthly transfers to send. Open Finance to send them with PayPal:", "تحويلات شهرية لازم تنبعت. افتحوا المالية لتبعتوها عن طريق PayPal:") + Lines(due.Take(Shown).Select(s => s.FullName + " — " + Money(s.Amount, r))) + More(due.Count, r), P("billing-management"));
            }
            case "refunds" or "refund":
            {
                var list = await db.Payments.AsNoTracking().Include(p => p.User).Include(p => p.Booking!).ThenInclude(b => b.Specialist).ThenInclude(s => s.User)
                    .Where(p => p.BookingId != null && p.Status == "refund_pending")
                    .OrderBy(p => p.PaidAt).ToListAsync();
                if (list.Count == 0) return Say(r.T("No refund is due.", "ما في استرجاعات مستحقة."), P("billing-management"));
                string Name(Payment p) => p.User.FullName;
                var (found, note) = Match(list, r, Name);
                if (found.Count == 0) return NoMatch(r, P("billing-management"));
                return new Answer(200, note + r.T("Refunds due. This only records a refund you already sent:", "استرجاعات مستحقة. الزر بيسجّل بس إنكم رجّعتوا المبلغ:") + More(found.Count, r),
                    found.Take(Shown).Select(p =>
                    {
                        var amount = Money(p.Amount, r);
                        var change = new JsonObject { ["id"] = p.Booking!.ClientId, ["sessionPayment"] = new JsonObject { ["status"] = "refunded" } };
                        return new Card(Name(p) + " — " + amount, r.T("Session on ", "جلسة ") + Day(p.Booking.SessionDate, r) + "\n" + p.Reference,
                        [
                            new CardAction(r.T("Record refund", "سجّل الاسترجاع"), "/admin/data/booking", new() { ["json"] = change.ToJsonString() },
                                r.T($"Refund of {amount} recorded.", $"انسجّل استرجاع {amount}."))
                        ]);
                    }).ToList(), [P("billing-management")]);
            }
            case "suspend" or "reactivate":
            {
                var suspend = r.Intent == "suspend";
                var status = suspend ? "approved" : "suspended";
                var list = await db.Specialists.AsNoTracking().Include(s => s.User).Include(s => s.Specialty).Where(s => s.VerificationStatus == status).OrderBy(s => s.User.FullName).ToListAsync();
                if (list.Count == 0) return Say(suspend ? r.T("There is no approved specialist to suspend.", "ما في مختص معتمد لإيقافه.") : r.T("No specialist is suspended.", "ما في مختص موقوف."), P("specialists-management"));
                var (found, note) = Match(list, r, s => s.User.FullName + " " + s.User.Email);
                if (found.Count == 0) return NoMatch(r, P("specialists-management"));
                return new Answer(200, note + r.T("Check the specialist, then confirm:", "تأكدوا من المختص وبعدها أكّدوا:") + More(found.Count, r),
                    found.Take(Shown).Select(s =>
                    {
                        var change = new JsonObject { ["id"] = s.ClientId, ["status"] = suspend ? "suspended" : "approved" };
                        return new Card(s.User.FullName, r.T(s.Specialty.NameEn, s.Specialty.NameAr) + "\n" + s.User.Email,
                        [
                            new CardAction(suspend ? r.T("Suspend", "إيقاف") : r.T("Reactivate", "إعادة تفعيل"), "/admin/data/specialist-status", new() { ["json"] = change.ToJsonString() },
                                suspend ? r.T($"{s.User.FullName} is suspended.", $"انوقف {s.User.FullName}.") : r.T($"{s.User.FullName} is active again.", $"رجع {s.User.FullName} فعّال."), suspend,
                                suspend ? new InputBox(r.T("Reason (at least 5 letters)", "السبب (5 أحرف على الأقل)"), r.Text, 5, Json: "suspensionReason") : null)
                        ]);
                    }).ToList(), [P("specialists-management")]);
            }
            case "activate_account":
            {
                var list = await db.Users.AsNoTracking().Where(u => u.Status == "inactive").OrderBy(u => u.FullName).ToListAsync();
                if (list.Count == 0) return Say(r.T("No account is deactivated.", "ما في حسابات موقوفة."), P("users-management"));
                var (found, note) = Match(list, r, u => u.FullName + " " + u.Email);
                if (found.Count == 0) return NoMatch(r, P("users-management"));
                return new Answer(200, note + r.T("Check the account, then confirm:", "تأكدوا من الحساب وبعدها أكّدوا:") + More(found.Count, r),
                    found.Take(Shown).Select(u => new Card(u.FullName, u.Email ?? "",
                    [
                        new CardAction(r.T("Activate", "تفعيل"), "/admin/data/account-status", new() { ["json"] = new JsonObject { ["accountId"] = u.Id, ["status"] = "active" }.ToJsonString() },
                            r.T($"{u.FullName}'s account is active.", $"تفعّل حساب {u.FullName}."), false, new InputBox(r.T("Reason (at least 5 letters)", "السبب (5 أحرف على الأقل)"), r.Text, 5, Json: "reason"))
                    ])).ToList(), [P("users-management")]);
            }
            case "deactivate_account":
                return Say(r.T("Deactivating an account can pause a family's billing and leave a child without a main caregiver, so it is done on the Users page, where you see these effects first.",
                    "إيقاف الحساب ممكن يوقف فواتير عائلة ويترك طفل بدون مسؤول، فبيصير من صفحة المستخدمين لأنها بتعرض هالتأثيرات قبل."), P("users-management"));
            case "commission":
            {
                var current = await directory.CommissionRateAsync();
                var number = NumberPattern().Match(Digits(r.Text));
                if (!number.Success || !decimal.TryParse(number.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) || rate > 100)
                    return Say(r.T($"The commission is {Num(current)}%. Which percentage do you want, from 0 to 100?", $"العمولة هلّق {Num(current)}%. كم بدكم تصير، من 0 لـ 100؟"), P("billing-management"));
                return new Answer(200, r.T("This applies to sessions paid from now on:", "بينطبق على الجلسات اللي بتندفع من هلّق:"),
                    [new Card(Num(current) + "% → " + Num(rate) + "%", r.T("RAFIQ commission per session", "عمولة رفيق من كل جلسة"),
                    [
                        new CardAction(r.T("Change commission", "تغيير العمولة"), "/admin/data/setting", new() { ["key"] = "commissionRate", ["value"] = Num(rate) },
                            r.T($"The commission is now {Num(rate)}%.", $"صارت العمولة {Num(rate)}%."), true)
                    ])], [P("billing-management")]);
            }
            default:   // tickets, ticket_reply, ticket_resolve
            {
                var list = await db.SupportTickets.AsNoTracking().Include(t => t.TicketMessages).Where(t => t.Status != "resolved" && t.ClientId != null).OrderBy(t => t.UpdatedAt).ToListAsync();
                if (list.Count == 0) return Say(r.T("There are no open support requests.", "ما في طلبات دعم مفتوحة."), P("support-requests"));
                var (found, note) = Match(list, r, t => t.Name + " " + t.Email + " " + t.Subject);
                if (found.Count == 0) return NoMatch(r, P("support-requests"));
                return new Answer(200, note + r.T($"{found.Count} open:", $"{found.Count} مفتوحة:") + More(found.Count, r),
                    found.Take(Shown).Select(t =>
                    {
                        var actions = new List<CardAction>();
                        if (r.Intent != "ticket_resolve") actions.Add(new CardAction(r.T("Reply", "رد"), "/support/tickets/reply", new() { ["id"] = t.ClientId!, ["admin"] = "true" },
                            r.T("Your reply was sent.", "انبعت ردكم."), false, new InputBox(r.T("Your reply", "ردكم"), r.Intent == "ticket_reply" ? r.Text : "", 1, Field: "body")));
                        if (r.Intent != "ticket_reply") actions.Add(new CardAction(r.T("Mark resolved", "انحل الطلب"), "/support/tickets/status", new() { ["id"] = t.ClientId!, ["status"] = "resolved" },
                            r.T("The request is resolved.", "تسكّر الطلب.")));
                        var last = t.TicketMessages.OrderByDescending(m => m.TicketMessageId).FirstOrDefault()?.Body ?? "";
                        return new Card(t.Subject, t.Name + "\n" + (last.Length > 160 ? last[..160] + "…" : last), actions);
                    }).ToList(), [P("support-requests")]);
            }
        }
    }

    private async Task<List<ApplicationUser>> PeopleAsync(Request r) =>
        (await db.Users.AsNoTracking().OrderBy(u => u.FullName).ToListAsync()).Where(u => Named(r, u.FullName + " " + u.Email)).ToList();

    // ---------- wording ----------

    private static Answer Say(string text, Link link) => new(200, text, Links: [link]);

    private static Answer Talk(Request r, bool admin) => new(200, r.Reply.Length > 0 ? r.Reply : admin
        ? r.T("I could not reach the AI model right now. I can still answer about: what needs attention, support requests, refunds, transfers, revenue and today's appointments.",
            "ما قدرت أوصل لموديل الذكاء هلّق. بس بقدر أجاوب عن: شو بيستناكم، طلبات الدعم، الاسترجاعات، التحويلات، الإيرادات ومواعيد اليوم.")
        : r.T("I could not reach the AI model right now. I can still answer about: today's appointments, requests, messages, reports and earnings.",
            "ما قدرت أوصل لموديل الذكاء هلّق. بس بقدر أجاوب عن: مواعيد اليوم، الطلبات، الرسائل، التقارير والأرباح."));

    private static Answer Open(Request r, (string Key, string En, string Ar)[] pages, string area)
    {
        var wanted = r.Text.ToLowerInvariant();
        return pages.Any(p => p.Key == wanted) ? Say(r.T("Here it is:", "تفضلوا:"), Page(r, pages, area, wanted))
            : new Answer(200, r.T("Which page do you want?", "أي صفحة بدكم؟"), Links: pages.Select(p => Page(r, pages, area, p.Key)).ToList());
    }

    private static Link Page(Request r, (string Key, string En, string Ar)[] pages, string area, string key)
    {
        var p = pages.First(x => x.Key == key);
        return new Link(r.T(p.En, p.Ar), "/" + PageLinks.ActionName(area) + "/" + PageLinks.ActionName(key));
    }

    // The records that fit the name in the question. When none fits, a list shows everything and says so,
    // but an action offers nothing: another person's card must never stand in for the one that was named.
    private static (List<T> Found, string Note) Match<T>(List<T> list, Request r, Func<T, string?> name)
    {
        if (r.Who == "") return (list, "");
        var found = list.Where(x => Named(r, name(x))).ToList();
        if (found.Count > 0) return (found, "");
        return Lists.Contains(r.Intent) ? (list, r.T($"I found no match for “{r.Who}”, so here is the whole list.\n", $"ما لقيت «{r.Who}»، فهاي القائمة كاملة.\n")) : ([], "");
    }

    private static readonly string[] Lists = ["upcoming", "requests", "payouts", "refunds", "tickets"];
    private static Answer NoMatch(Request r, Link page) => Say(r.T($"I found no match for “{r.Who}” here, so nothing is prepared. Write the name as it is registered.",
        $"ما لقيت «{r.Who}» هون، فما جهّزت أي إجراء. اكتبوا الاسم متل ما هو مسجّل."), page);

    // Every word of the name, in either script, is part of the record's name.
    private static bool Named(Request r, string? name)
    {
        var n = Fold(name ?? "");
        return new[] { r.Who, r.Who2 }.Any(w => Fold(w).Split(' ', StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } words && words.All(n.Contains));
    }

    internal static string Fold(string text) => Spaces().Replace(text.ToLowerInvariant()
        .Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ى', 'ي').Replace('ة', 'ه'), " ").Trim();
    internal static string Digits(string text) => string.Concat(text.Select(c => c is >= '٠' and <= '٩' ? (char)(c - '٠' + '0') : c == '٫' ? '.' : c));
    private static string Lines(IEnumerable<string> rows) => string.Concat(rows.Select(x => "\n• " + x));
    private static string More(int count, Request r) => count <= Shown ? "" : "\n" + r.T($"Showing {Shown} of {count}.", $"المعروض {Shown} من {count}.");
    private static string Num(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Money(decimal value, Request r) => value.ToString("0.00", CultureInfo.InvariantCulture) + r.T(" JOD", " د.أ");
    private static string Clock(TimeOnly t, Request r) => t.ToString("h:mm", CultureInfo.InvariantCulture) + (t.Hour < 12 ? r.T(" AM", " صباحًا") : r.T(" PM", " مساءً"));
    private static string BookingLine(Booking b, Request r) => Day(b.SessionDate, r) + " " + Clock(b.SessionTime, r) + " · " + (b.ConsultationType == "online" ? r.T("online", "أونلاين") : r.T("in person", "حضوري"));

    private static string Day(DateOnly d, Request r)
    {
        var culture = new CultureInfo(r.Ar ? "ar-JO" : "en-GB");
        culture.DateTimeFormat.Calendar = new GregorianCalendar();
        return d.ToString(r.Ar ? "dddd d'/'M'/'yyyy" : "ddd d MMM yyyy", culture);
    }

    private static string StatusText(Booking b, Request r) => b.Status switch
    {
        BookingService.Requested => r.T("waiting for an answer", "بانتظار الرد"),
        BookingService.Proposed => r.T("new time proposed", "انعرض وقت جديد"),
        BookingService.Completed => r.T("completed", "خلصت"),
        _ => b.Payments.Any(p => p.Status == "paid") ? r.T("confirmed, paid", "مؤكد ومدفوع") : r.T("confirmed, not paid yet", "مؤكد، لسا مش مدفوع")
    };

    // ---------- the conversation (private to this account) ----------

    private void Store(ApplicationUser me, string sender, string text, string source) => db.AiChatMessages.Add(new AiChatMessage
    {
        ClientId = "staff_" + Guid.NewGuid().ToString("N"), Sender = sender, Source = source, UserId = me.Id, CreatedAt = DateTime.UtcNow,
        Content = text.Length > AiAssistantService.MaxStored ? text[..AiAssistantService.MaxStored] : text
    });

    private IQueryable<AiChatMessage> Mine(ApplicationUser me) =>
        db.AiChatMessages.Where(m => m.UserId == me.Id && m.ChildId == null && m.Source != null && m.Source.StartsWith("staff-") && m.Content != "");

    public async Task<object> HistoryAsync(ApplicationUser me)
    {
        var rows = await Mine(me).AsNoTracking().OrderByDescending(m => m.AiMessageId).Take(30).Select(m => new { m.Sender, Text = m.Content }).ToListAsync();
        rows.Reverse();
        return rows;
    }

    // Keeps the "done" line of a confirmed card in the conversation.
    public async Task NoteAsync(ApplicationUser me, string? text)
    {
        text = text?.Trim();
        if (text is not { Length: > 0 and <= 300 }) return;
        Store(me, "ai", text, RecordSource);
        await db.SaveChangesAsync();
    }

    // Clearing empties the texts; this hour's questions still count towards the limit.
    public async Task ClearAsync(ApplicationUser me)
    {
        var hour = DateTime.UtcNow.AddHours(-1);
        await Mine(me).Where(m => m.Source != AskedSource || m.CreatedAt < hour).ExecuteDeleteAsync();
        await Mine(me).ExecuteUpdateAsync(s => s.SetProperty(m => m.Content, ""));
    }

    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"\d+(\.\d+)?")] private static partial Regex NumberPattern();
}
