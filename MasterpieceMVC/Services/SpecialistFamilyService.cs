using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <summary>What the family did at home with one report: each recommendation and its answer, and a note.</summary>
public record HomeAnswers(string BookingId, DateOnly Visit, DateTime UpdatedAt, List<(string Text, string Status)> Lines, string? Note)
{
    public static Words StatusName(string status) => status switch
    {
        "tried" => new("Tried it", "جرّبوها"), "question" => new("Has a question", "عندهم سؤال"), _ => new("Not yet", "ليس بعد")
    };
}

/// <summary>One journal entry the family shares with this specialist (only with an active follow-up).</summary>
public record SharedEntry(string Id, bool IsActivity, string Text, Words? Title, string? By, DateTime At, Words? Outcome, string? ActivityId, string? Skill, string Fingerprint);

/// <summary>The report form as it is sent by the page.</summary>
public class ReportInput
{
    public string? Summary { get; set; }
    public string? Observations { get; set; }
    public string? Recommendations { get; set; }
    public string? FollowUp { get; set; }
    public string? NextSteps { get; set; }
    public string? SpecialistNote { get; set; }
    public List<string> Areas { get; set; } = [];
    public List<string> Activities { get; set; } = [];

    public static List<string> Lines(string? text) => (text ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
}

/// <summary>A home activity the specialist can suggest: from the activity library, or a game on the screen.</summary>
public record ActivityChoice(string Key, Words Title, bool OnScreen);

/// <summary>One appointment, on its three pages: details, session notes and report.</summary>
public class SessionPage
{
    public required DaySession Session { get; init; }
    public required string Step { get; init; }
    public required Words Age { get; init; }
    public required string Price { get; init; }
    public required Words Payment { get; init; }
    public string? Questions { get; init; }
    public string? DeclineReason { get; init; }
    public string? ProposalNote { get; init; }
    public SessionNote? Note { get; init; }
    public List<HomeAnswers> Home { get; init; } = [];
    public List<SharedEntry> Shared { get; init; } = [];
    public List<DaySession> Earlier { get; init; } = [];
    public string? Thread { get; init; }
    public string? Care { get; init; }
    public List<(DateOnly Day, List<TimeOnly> Times)> Free { get; init; } = [];

    // The report page only.
    public ReportInput Report { get; init; } = new();
    public DateTime? SentAt { get; init; }
    public bool HasDraft { get; init; }
    public bool Preview { get; init; }
    public List<ActivityChoice> Choices { get; init; } = [];
    public Words[] Ideas { get; init; } = [];

    /// <summary>Notes belong to accepted sessions, a report to completed ones (BookingService and ReportService check the same).</summary>
    public bool CanTakeNotes => Session.State is SessionState.Unpaid or SessionState.Ready or SessionState.ToClose or SessionState.ReportDue or SessionState.Done;
    public bool CanReport => Session.State is SessionState.ReportDue or SessionState.Done;
    public bool CanSuggest => Session.State is SessionState.Requested or SessionState.RequestLate or SessionState.Unpaid or SessionState.Ready or SessionState.Missed;
}

/// <summary>The printed report: the visit, and who wrote it.</summary>
public record ReportPaper(SessionPage Page, string Specialist, Words Specialty, Words Age, bool Mine);

/// <summary>A child the specialist has met, with the sessions and what came back from home.</summary>
public record PastFamily(string ChildId, string Child, Words Age, List<DaySession> Sessions, HomeAnswers? Home)
{
    public SessionParent? Parent => Sessions[0].AskedBy;
    public int ReportsDue => Sessions.Count(s => s.State == SessionState.ReportDue);
}

public record PastModel(string Filter, string? Search, List<PastFamily> Families, int All, int Due, int Answered);

/// <summary>The child beside a conversation or a follow-up: who it is, who the parent is, and the sessions.</summary>
public record CareAbout(string Thread, string Child, Words Age, SessionParent Parent, string? Status, DateTime? Since, int ToReview, DaySession? Next, DaySession? Last, bool OnMessages);
public record CareCard(string Thread, string ChildId, string Child, Words Age, SessionParent Parent, string Status, DateTime RequestedAt, DateTime? RespondedAt, int ToReview);
public record CareReview(Words Decision, string Note, DateTime At, Words? Guidance, DateOnly? Until, bool Outdated);

public class FollowUpModel
{
    public required string Tab { get; init; }
    public required List<CareCard> List { get; init; }
    public int Pending { get; init; }
    public int Active { get; init; }
    public int Closed { get; init; }
    public CareCard? Open { get; init; }
    public CareAbout? About { get; init; }
    public string? Intro { get; init; }
    public bool Observations { get; init; }
    public bool Activities { get; init; }
    public bool Earlier { get; init; }
    public bool MayGuide { get; init; }
    public DateOnly? KnownSince { get; init; }
    public List<(Words Ability, Words State)> Readiness { get; init; } = [];
    public List<(SharedEntry Entry, List<CareReview> Reviews)> Entries { get; init; } = [];
}

public class ReviewInput
{
    public string Thread { get; set; } = "";
    public string Record { get; set; } = "";
    public string Stamp { get; set; } = "";
    public string? Decision { get; set; }
    public string? Note { get; set; }
    public string Mode { get; set; } = "none";
    public string? Skill { get; set; }
    public int Days { get; set; } = 14;
    public string? Ability { get; set; }
    public string? Readiness { get; set; }
}

public record ThreadCard(string Id, string ChildId, string Child, SessionParent Parent, string? Last, bool LastMine, DateTime At, int Unread, string? Care)
{
    public bool IsOpen => Care is "active" or "pending";
}
public record TalkLine(bool Mine, string Name, string Text, DateTime At);
public record MessagesModel(List<ThreadCard> Threads, ThreadCard? Open, List<TalkLine> Lines, CareAbout? About);

/// <summary>What the specialist's pages about one family show: an appointment, its notes and report, past sessions,
/// ongoing follow-up and messages. It only reads; changes go through BookingService, ReportService and MessagingService.</summary>
public class SpecialistFamilyService(ApplicationDbContext db, SpecialistDayService day, BookingService bookings, MessagingService messaging, FamilyService families)
{
    // ---------- words ----------

    public static readonly (string Key, Words Name)[] Areas =
    [
        ("development", new("Development", "النمو")), ("speech", new("Speech and language", "النطق واللغة")), ("behaviour", new("Behaviour and attention", "السلوك والانتباه")),
        ("emotional", new("Feelings", "المشاعر")), ("learning", new("Learning", "التعلّم")), ("sensory", new("Senses", "الحواس")), ("feeding", new("Feeding", "الأكل")),
        ("sleep", new("Sleep", "النوم")), ("medical", new("Physical health", "الصحة الجسدية")), ("genetic", new("Genetic syndromes", "المتلازمات الوراثية")), ("everyday", new("Everyday life", "الحياة اليومية"))
    ];
    private static readonly (string Id, Words Title, int From, int Before)[] Games =
        [("shapes", new("Shape match", "نطابق الأشكال"), 24, 84), ("sizes", new("Big and small", "كبير وصغير"), 24, 60), ("feelings", new("Feelings faces", "وجوه المشاعر"), 36, 84)];

    // Follow-up: the same keys as parent/activity-matching.js.
    public static readonly (string Key, Words Name)[] Decisions =
    [
        ("reviewed", new("I read it, nothing more needed", "قرأته ولا يحتاج شيئًا")), ("clarification", new("I need more detail", "أحتاج تفاصيل أكثر")),
        ("adapt_activity", new("Change the activity", "نعدّل النشاط")), ("appointment", new("Let us book a session", "نحتاج جلسة"))
    ];
    public static readonly (string Key, Words Name)[] Skills =
    [
        ("communication", new("Communication", "التواصل واللغة")), ("social", new("Taking turns", "التفاعل وتبادل الأدوار")), ("fine_motor", new("Using the hands", "استخدام اليدين")),
        ("thinking", new("Attention and thinking", "الانتباه وحل المشكلات")), ("creativity", new("Imagination", "الخيال والقصص")), ("self_help", new("Everyday tasks", "المهام اليومية"))
    ];
    public static readonly (string Key, Words Name)[] Abilities =
    [
        ("handling", new("Holding large objects", "إمساك أشياء كبيرة")), ("turns", new("A back-and-forth game", "لعبة بتبادل الأدوار")), ("pretend", new("Simple pretend play", "لعب تخيّلي بسيط")),
        ("ideas", new("Sharing an idea", "التعبير عن فكرة")), ("matching", new("Simple matching", "مطابقة بسيطة"))
    ];
    public static readonly (string Key, Words Name)[] ReadinessNames =
        [("with_support", new("With help", "بمساعدة")), ("comfortable", new("Comfortable now", "مرتاح بها الآن")), ("not_yet", new("Not yet", "ليس بعد"))];
    public static readonly (string Key, Words Name)[] Guides =
    [
        ("none", new("No change", "بدون تغيير")), ("prefer_skill", new("Focus on a skill", "التركيز على مهارة")), ("supported_level", new("Play led by an adult", "لعب يقوده الكبار")),
        ("confirmed_readiness", new("Record what the child can do", "تسجيل ما يقدر عليه الطفل")), ("pause_activity", new("Pause this activity", "إيقاف هذا النشاط مؤقتًا"))
    ];
    public static Words Name((string Key, Words Name)[] list, string? key) => list.FirstOrDefault(x => x.Key == key).Name ?? new(key ?? "", key ?? "");

    private static readonly Words[] SpeechIdeas =
    [
        new("Name what your child looks at, in short words, 5 times a day.", "سمّوا ما ينظر إليه طفلكم بكلمات قصيرة، 5 مرات يوميًا."), new("Wait 5 seconds before helping, so your child can try to ask.", "انتظروا 5 ثوانٍ قبل المساعدة ليحاول طفلكم الطلب."),
        new("Read one picture book together every evening.", "اقرأوا كتاب صور واحدًا معًا كل مساء.")
    ];
    private static readonly Words[] FeelingIdeas =
    [
        new("Give a 5-minute warning before changing activity.", "نبّهوا قبل تغيير النشاط بخمس دقائق."), new("Keep the same short bedtime routine every night.", "حافظوا على روتين نوم قصير ثابت كل ليلة."),
        new("Name the feeling calmly: “You are angry because…”.", "سمّوا الشعور بهدوء: «أنت غاضب لأن…».")
    ];
    private static readonly Words[] PlayIdeas =
    [
        new("Play on the floor together for ten minutes a day.", "العبوا معًا على الأرض عشر دقائق يوميًا."), new("Let your child choose the game, and follow the lead.", "اتركوا طفلكم يختار اللعبة واتبعوه."),
        new("Try one new step at a time, and praise the try.", "جرّبوا خطوة جديدة واحدة كل مرة، وامدحوا المحاولة.")
    ];

    private static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
    private static DateTime Local(string? stamp) =>
        DateTime.TryParse(stamp, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind | DateTimeStyles.AllowWhiteSpaces, out var d) ? (d.Kind == DateTimeKind.Local ? d : Local(d)) : DateTime.Now;
    private static string? Str(JsonNode? o, string key) => (o as JsonObject)?[key] is JsonValue v && v.TryGetValue<string>(out var s) && s.Length > 0 ? s : null;
    private static bool Flag(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    // ---------- one appointment ----------

    /// <returns>Null when the appointment does not exist or belongs to another specialist.</returns>
    public async Task<SessionPage?> SessionAsync(Specialist me, string? id, string step, bool preview = false)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var b = await bookings.Query().AsNoTracking().AsSplitQuery().Include(x => x.Report!).ThenInclude(r => r.ReportRecommendations)
            .Include(x => x.User).Include(x => x.Child).ThenInclude(c => c.Family).ThenInclude(f => f.FamilyMembers).Include(x => x.Payments).ThenInclude(p => p.User)
            .FirstOrDefaultAsync(x => x.ClientId == id && x.SpecialistId == me.SpecialistId);
        if (b == null) return null;
        var session = SpecialistDayService.Card(b);
        var data = SpecialistDirectory.ParseObject(b.DataJson);
        var thread = await db.Conversations.AsNoTracking().Where(t => t.ChildId == b.ChildId && t.SpecialistId == me.SpecialistId).Select(t => t.ClientId).FirstOrDefaultAsync();
        var care = await db.CareConnections.AsNoTracking().Where(c => c.ChildId == b.ChildId && c.SpecialistId == me.SpecialistId).Select(c => c.Status).FirstOrDefaultAsync();
        var home = await HomeAsync(me, b.ChildId);
        var onReport = step == "report";
        var sent = b.Report is { Status: "submitted" };
        var paid = b.Payments.FirstOrDefault(p => p.Status is "paid" or "refunded");
        var suggest = session.State is SessionState.Requested or SessionState.RequestLate or SessionState.Unpaid or SessionState.Ready or SessionState.Missed;
        return new SessionPage
        {
            Session = session, Step = step, Age = Words.Age(b.Child.DateOfBirth),
            Price = b.Price.ToString("0.##", CultureInfo.InvariantCulture) + " " + (string.IsNullOrEmpty(me.Currency) ? "JOD" : me.Currency),
            Payment = paid?.Status switch
            {
                "paid" => new("Paid", "مدفوعة"), "refunded" => new("Refunded", "أُعيد المبلغ"),
                _ => session.IsOff ? new("Not charged", "لم تُدفع") : new("Not paid yet", "لم تُدفع بعد")
            },
            Questions = Str(data, "familyQuestions"), DeclineReason = Str(data, "declineReason"), ProposalNote = Str(data["proposal"], "note"), Note = b.SessionNote,
            // On the report: the answers to this report once it is sent, earlier ones while writing.
            Home = (onReport && sent ? home.Where(h => h.BookingId == b.ClientId) : home).Take(2).ToList(),
            Shared = onReport ? [] : (await SharedAsync(me)).GetValueOrDefault(b.Child.ClientId)?.Take(4).ToList() ?? [],
            Earlier = step != "details" ? [] : (await day.SessionsAsync(me.SpecialistId)).Select(x => x.Card)
                .Where(c => c.ChildId == b.Child.ClientId && c.Id != b.ClientId && c.State is SessionState.Done or SessionState.ReportDue).OrderByDescending(c => c.Start).Take(5).ToList(),
            Thread = thread, Care = care,
            Free = step == "details" && suggest ? await bookings.FreeTimesAsync(me.SpecialistId, b.BookingId) : [],
            Report = onReport ? ReportOf(b) : new(), SentAt = sent && b.Report!.SubmittedAt is { } at ? Local(at) : null, HasDraft = b.Report is { Status: "draft" }, Preview = preview && b.Report is { Status: "draft" },
            Choices = onReport ? await ChoicesAsync(b.Child) : [],
            Ideas = b.Specialist.Specialty.SpecialtyKey switch { "speech" => SpeechIdeas, "psychology" or "behavior" or "family" => FeelingIdeas, _ => PlayIdeas }
        };
    }

    private static ReportInput ReportOf(Booking b)
    {
        if (b.Report == null) return new();
        var extra = SpecialistDirectory.ParseObject(b.Report.DataJson);
        return new()
        {
            Summary = b.Report.Summary, Observations = b.Report.Observations, FollowUp = b.Report.FollowUpPlan,
            Recommendations = string.Join('\n', b.Report.ReportRecommendations.OrderBy(r => r.OrderNo).Select(r => r.Text)),
            NextSteps = Str(extra, "nextSteps"), SpecialistNote = Str(extra, "specialistNote"),
            Areas = (extra["areasDiscussed"] as JsonArray)?.Select(x => x!.ToString()).ToList() ?? [],
            Activities = (extra["homeActivities"] as JsonArray)?.Select(x => Str(x, "kind") + ":" + Str(x, "id")).ToList() ?? []
        };
    }

    /// <summary>A sent report on paper, for the specialist who wrote it and the family that reads it. Null for anyone else.</summary>
    public async Task<ReportPaper?> PaperAsync(string userId, string? booking)
    {
        var b = await db.Bookings.AsNoTracking().Where(x => x.ClientId == booking && x.Report!.Status == "submitted")
            .Include(x => x.Child).Include(x => x.Specialist).ThenInclude(s => s.User).Include(x => x.Specialist).ThenInclude(s => s.Specialty).FirstOrDefaultAsync();
        if (b == null || b.Specialist.UserId != userId && !await families.CanAccessChildAsync(b.ChildId, userId)) return null;
        return await SessionAsync(b.Specialist, booking, "report") is { SentAt: not null } page
            ? new(page, b.Specialist.User.FullName, new(b.Specialist.Specialty.NameEn, b.Specialist.Specialty.NameAr), Words.Age(b.Child.DateOfBirth, b.SessionDate), b.Specialist.UserId == userId) : null;
    }

    // Activities that suit the child's age today.
    private async Task<List<ActivityChoice>> ChoicesAsync(Child child)
    {
        var months = AiAssistantService.AgeMonths(child);
        var library = await db.Activities.AsNoTracking().Where(a => !a.IsPaused && months >= a.MinAgeMonths && months < a.MaxAgeMonths).OrderBy(a => a.ActivityId).ToListAsync();
        return library.Select(a => new ActivityChoice("together:" + a.ActivityKey, new(a.TitleEn, a.TitleAr), false))
            .Concat(Games.Where(g => months >= g.From && months < g.Before).Select(g => new ActivityChoice("screen:" + g.Id, g.Title, true))).ToList();
    }

    /// <summary>The report as ReportService reads it.</summary>
    public static JsonObject ReportJson(SessionPage page, ReportInput input, bool send)
    {
        static string Text(string? s) => (s ?? "").Replace("\r\n", "\n").Trim();
        var known = page.Choices.ToDictionary(c => c.Key);
        return new JsonObject
        {
            ["bookingId"] = page.Session.Id, ["status"] = send ? "submitted" : "draft",
            ["summary"] = Text(input.Summary), ["observations"] = Text(input.Observations), ["recommendations"] = Text(input.Recommendations), ["followUp"] = Text(input.FollowUp),
            ["nextSteps"] = Text(input.NextSteps), ["specialistNote"] = Text(input.SpecialistNote),
            ["areasDiscussed"] = new JsonArray(input.Areas.Where(a => Areas.Any(x => x.Key == a)).Distinct().Select(a => (JsonNode)a).ToArray()),
            ["homeActivities"] = new JsonArray(input.Activities.Where(known.ContainsKey).Distinct().Select(k => (JsonNode)new JsonObject
                { ["kind"] = k[..k.IndexOf(':')], ["id"] = k[(k.IndexOf(':') + 1)..], ["title"] = known[k].Title.English }).ToArray()),
            ["consultationDate"] = BookingService.DateText(page.Session.Date), ["consultationType"] = page.Session.Online ? "online" : "in-person",
            ["reportDate"] = BookingService.DateText(DateOnly.FromDateTime(DateTime.Now))
        };
    }

    // ---------- what came back from home ----------

    private async Task<List<HomeAnswers>> HomeAsync(Specialist me, int? childId = null)
    {
        var rows = await db.ReportFollowUps.AsNoTracking().AsSplitQuery().Where(f => f.Report.Status == "submitted" && f.Report.Booking.SpecialistId == me.SpecialistId && (childId == null || f.Report.Booking.ChildId == childId))
            .Include(f => f.Report).ThenInclude(r => r.Booking).ThenInclude(b => b.Child).Include(f => f.FollowUpResponses).ThenInclude(r => r.ReportRecommendation).ToListAsync();
        return rows.Where(f => !string.IsNullOrWhiteSpace(f.Note) || f.FollowUpResponses.Any(r => r.Status != "planned")).OrderByDescending(f => f.UpdatedAt)
            .Select(f => new HomeAnswers(f.Report.Booking.ClientId, f.Report.Booking.SessionDate, Local(f.UpdatedAt),
                f.FollowUpResponses.OrderBy(r => r.ReportRecommendation.OrderNo).Select(r => (r.ReportRecommendation.Text, r.Status)).ToList(), string.IsNullOrWhiteSpace(f.Note) ? null : f.Note)).ToList();
    }

    // MessagingService decides what is shared; here it only becomes something a page can draw. Newest first, by child.
    private async Task<Dictionary<string, List<SharedEntry>>> SharedAsync(Specialist me)
    {
        var raw = new Dictionary<string, string?>();
        await messaging.FillSharedRecordsAsync(raw, me);
        const string prefix = "rafiqAgeObservations_";
        var titles = await db.Activities.AsNoTracking().ToDictionaryAsync(a => a.ActivityKey, a => new Words(a.TitleEn, a.TitleAr));
        return raw.Where(x => x.Key.StartsWith(prefix)).ToDictionary(x => x.Key[prefix.Length..], x =>
            ((JsonNode.Parse(x.Value ?? "[]") as JsonArray) ?? []).OfType<JsonObject>().Select(o => Entry(o, titles)).OrderByDescending(e => e.At).ToList());
    }

    // An activity shows its name in the page's language and what the family wrote about it.
    private static SharedEntry Entry(JsonObject o, Dictionary<string, Words> titles) => new(Str(o, "id") ?? "", Str(o, "type") == "daily-moment", (Str(o, "type") == "daily-moment" ? Str(o, "note") : Str(o, "text")) ?? "",
        titles.GetValueOrDefault(Str(o, "activityId") ?? "") ?? (Str(o, "activityTitle") is { } title ? new(title, title) : null), Str(o, "createdByName"), Local(Str(o, "createdAt")),
        Str(o, "outcome") switch
        {
            "tried" => new("They tried it", "جرّبوه"), "enjoyed" => new("Enjoyed it", "استمتع به"), "later" => new("Maybe later", "ربما لاحقًا"), "not-for-us" => new("Not for them", "لا يناسبهم"), _ => null
        }, Str(o, "activityId"), Str(o, "targetSkill"), Fingerprint(o));

    // The same text as JSON.stringify makes in shared/care-connections.js: the parent's page uses it to see that an entry changed after a review.
    private static string Fingerprint(JsonObject o)
    {
        var s = new StringBuilder("[");
        foreach (var part in new[] { Str(o, "id"), Str(o, "text"), Str(o, "note"), Str(o, "outcome"), Str(o, "updatedAt") ?? Str(o, "createdAt") })
        {
            if (s.Length > 1) s.Append(',');
            s.Append('"');
            foreach (var c in part ?? "")
                s.Append(c switch { '"' => "\\\"", '\\' => "\\\\", '\n' => "\\n", '\r' => "\\r", '\t' => "\\t", '\b' => "\\b", '\f' => "\\f", < ' ' => "\\u" + ((int)c).ToString("x4"), _ => c.ToString() });
            s.Append('"');
        }
        return s.Append(']').ToString();
    }

    // ---------- past sessions ----------

    /// <param name="filter">all, due (a report to write) or home (answers from home).</param>
    public async Task<PastModel> PastAsync(Specialist me, string? filter, string? search)
    {
        filter = filter is "due" or "home" ? filter : "all";
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var home = await HomeAsync(me);
        var list = (await day.SessionsAsync(me.SpecialistId)).Where(x => x.Card.State is SessionState.Done or SessionState.ReportDue).GroupBy(x => x.Card.ChildId).Select(g =>
        {
            var sessions = g.Select(x => x.Card).OrderByDescending(c => c.Start).ToList();
            return new PastFamily(g.Key, sessions[0].Child, Words.Age(g.First().Row.Child.DateOfBirth), sessions, home.FirstOrDefault(h => sessions.Any(s => s.Id == h.BookingId)));
        }).Where(f => search == null || f.Child.Contains(search, StringComparison.CurrentCultureIgnoreCase) || (f.Parent?.Name ?? "").Contains(search, StringComparison.CurrentCultureIgnoreCase)).OrderByDescending(f => f.Sessions[0].Start).ToList();
        var shown = filter switch { "due" => list.Where(f => f.ReportsDue > 0), "home" => list.Where(f => f.Home != null), _ => list };
        return new(filter, search, shown.ToList(), list.Count, list.Count(f => f.ReportsDue > 0), list.Count(f => f.Home != null));
    }

    // ---------- ongoing follow-up ----------

    private IQueryable<Conversation> Threads(Specialist me) => messaging.ForSpecialist(me.SpecialistId).AsNoTracking().AsSplitQuery()
        .Include(t => t.Child).ThenInclude(c => c.Family).ThenInclude(f => f.User).Include(t => t.Child).ThenInclude(c => c.Family).ThenInclude(f => f.FamilyMembers).Include(t => t.Messages).ThenInclude(m => m.User);

    /// <param name="tab">pending, active or closed. When it is not given: the open child's list, or the first list with someone in it.</param>
    public async Task<FollowUpModel> FollowUpAsync(Specialist me, string? tab, string? thread)
    {
        var threads = (await Threads(me).ToListAsync()).ToDictionary(t => t.ChildId);
        var rows = (await db.CareConnections.AsNoTracking().Include(c => c.User).Where(c => c.SpecialistId == me.SpecialistId).ToListAsync()).Where(c => threads.ContainsKey(c.ChildId)).ToList();
        var shared = await SharedAsync(me);

        List<JsonObject> Reviews(Conversation t) => (SpecialistDirectory.ParseObject(t.DataJson)["reviews"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        static string List(string status) => status is "pending" or "active" ? status : "closed";
        CareCard Card(CareConnection c)
        {
            var t = threads[c.ChildId];
            var done = Reviews(t).Select(r => Str(r, "recordId") + Str(r, "recordFingerprint")).ToHashSet();
            return new(t.ClientId!, t.Child.ClientId, t.Child.Name, Words.Age(t.Child.DateOfBirth), SessionParent.Of(c.User, t.Child.Family), c.Status, Local(c.RequestedAt), c.RespondedAt is { } at ? Local(at) : null,
                c.Status == "active" ? shared.GetValueOrDefault(t.Child.ClientId)?.Count(e => !done.Contains(e.Id + e.Fingerprint)) ?? 0 : 0);
        }
        var cards = rows.OrderByDescending(c => c.UpdatedAt).Select(c => (Row: c, Card: Card(c))).ToList();
        int Count(string name) => cards.Count(c => List(c.Card.Status) == name);

        var open = cards.FirstOrDefault(c => c.Card.Thread == thread);
        if (tab is not ("pending" or "active" or "closed")) tab = open.Card != null ? List(open.Card.Status) : Count("pending") > 0 || Count("active") == 0 ? "pending" : "active";
        var list = cards.Where(c => List(c.Card.Status) == tab).ToList();
        if (open.Card == null || List(open.Card.Status) != tab) open = list.FirstOrDefault();
        if (open.Card == null) return new() { Tab = tab, List = [], Pending = Count("pending"), Active = Count("active"), Closed = Count("closed") };

        var talk = threads[open.Row.ChildId];
        var (next, last) = await SessionsOfAsync(me, open.Card.ChildId);
        var extra = SpecialistDirectory.ParseObject(open.Row.DataJson);
        var active = open.Row.Status == "active";
        var entries = active ? shared.GetValueOrDefault(talk.Child.ClientId) ?? [] : [];
        var reviews = active ? Reviews(talk) : [];
        var readiness = new List<(Words, Words)>();
        if (active)
        {
            var raw = new Dictionary<string, string?>();
            await messaging.FillSharedRecordsAsync(raw, me);
            var abilities = SpecialistDirectory.ParseObject(raw.GetValueOrDefault("rafiqActivityProfile_" + talk.Child.ClientId))["abilities"];
            foreach (var (key, name) in Abilities) if (Str(abilities, key) is { } state && state != "unknown") readiness.Add((name, Name(ReadinessNames, state)));
        }
        return new()
        {
            Tab = tab, List = list.Select(c => c.Card).ToList(), Pending = Count("pending"), Active = Count("active"), Closed = Count("closed"), Open = open.Card,
            About = new(open.Card.Thread, open.Card.Child, open.Card.Age, open.Card.Parent, open.Card.Status, open.Card.RespondedAt, open.Card.ToReview, next, last, false),
            Intro = Str(extra, "requestId") is { } request ? talk.Messages.FirstOrDefault(m => m.IntroRequestId == request)?.Body : null,
            Observations = open.Row.ShareObservations, Activities = open.Row.ShareActivities, Earlier = Flag(extra, "includeEarlierRecords"),
            MayGuide = Flag(extra, "allowActivityGuidance") && open.Row.ShareActivities,
            KnownSince = BookingService.TryDate(Str(extra, "previousRelationshipSince"), out var since) ? since : null,
            Readiness = readiness,
            Entries = entries.Select(e => (e, reviews.Where(r => Str(r, "recordId") == e.Id).OrderByDescending(r => Str(r, "createdAt")).Select(r =>
            {
                var guide = r["activityGuidance"] as JsonObject;
                var mode = Str(guide, "mode");
                Words? words = mode == null ? null : Name(Guides, mode);
                if (mode == "prefer_skill") { var skill = Name(Skills, Str(guide, "skill")); words = new(words!.English + ": " + skill.English, words.Arabic + ": " + skill.Arabic); }
                if (mode == "confirmed_readiness") { var (a, s) = (Name(Abilities, Str(guide, "ability")), Name(ReadinessNames, Str(guide, "readiness"))); words = new(a.English + ": " + s.English, a.Arabic + ": " + s.Arabic); }
                return new CareReview(Name(Decisions, Str(r, "decision")), Str(r, "note") ?? "", Local(Str(r, "createdAt")), words,
                    Str(guide, "expiresAt") is { } until ? DateOnly.FromDateTime(Local(until)) : null, Str(r, "recordFingerprint") != e.Fingerprint);
            }).ToList())).ToList()
        };
    }

    /// <summary>The specialist's answer to one shared entry. MessagingService checks the permission and stores it.</summary>
    public async Task<MessagingService.Result> ReviewAsync(ApplicationUser user, Specialist me, ReviewInput input)
    {
        var childId = await messaging.ForSpecialist(me.SpecialistId).Where(t => t.ClientId == input.Thread).Select(t => t.Child.ClientId).FirstOrDefaultAsync();
        if (childId == null) return MessagingService.Result.Denied;
        var entry = (await SharedAsync(me)).GetValueOrDefault(childId)?.FirstOrDefault(e => e.Id == input.Record);
        if (entry == null) return MessagingService.Result.Bad("This entry is no longer shared.");
        if (entry.Fingerprint != input.Stamp) return MessagingService.Result.Bad("The family changed this entry. Read it again, then answer.");

        JsonObject? guide = null;
        if (input.Mode is not ("none" or ""))
        {
            if (input.Days is not (7 or 14 or 30)) return MessagingService.Result.Bad("Choose how long the suggestion lasts.");
            guide = new JsonObject { ["mode"] = input.Mode, ["expiresAt"] = DateTime.UtcNow.AddDays(input.Days).ToString("o") };
            switch (input.Mode)
            {
                case "prefer_skill" when Skills.Any(s => s.Key == input.Skill): guide["skill"] = input.Skill; break;
                case "supported_level": guide["maxDifficulty"] = 1; break;
                case "pause_activity" when entry is { IsActivity: true, ActivityId: not null }: guide["activityId"] = entry.ActivityId; break;
                case "confirmed_readiness" when Abilities.Any(a => a.Key == input.Ability) && ReadinessNames.Any(r => r.Key == input.Readiness):
                    guide["ability"] = input.Ability; guide["readiness"] = input.Readiness; break;
                default: return MessagingService.Result.Bad("Complete the change to the activity suggestions.");
            }
        }
        return await messaging.ReviewAsync(user, me, new JsonObject
        {
            ["threadId"] = input.Thread, ["recordId"] = input.Record, ["recordFingerprint"] = entry.Fingerprint, ["decision"] = input.Decision,
            ["note"] = input.Note?.Replace("\r\n", "\n"), ["activityGuidance"] = guide
        });
    }

    // The next session with a child, and the last one that took place.
    private async Task<(DaySession? Next, DaySession? Last)> SessionsOfAsync(Specialist me, string childId)
    {
        var sessions = (await day.SessionsAsync(me.SpecialistId)).Select(x => x.Card).Where(c => c.ChildId == childId && !c.IsOff).OrderBy(c => c.Start).ToList();
        return (sessions.FirstOrDefault(c => c.End > DateTime.Now && c.State is not (SessionState.Done or SessionState.ReportDue)), sessions.LastOrDefault(c => c.State is SessionState.Done or SessionState.ReportDue));
    }

    // ---------- messages ----------

    /// <param name="thread">The conversation to open; without it, the newest one.</param>
    /// <param name="about">Also the child beside the conversation. Not needed when only new messages are asked for.</param>
    /// <param name="booking">Or: the conversation about the child of this appointment.</param>
    public async Task<MessagesModel> MessagesAsync(Specialist me, string? thread, string? booking, bool about = true)
    {
        var rows = await Threads(me).ToListAsync();
        var care = await db.CareConnections.AsNoTracking().Where(c => c.SpecialistId == me.SpecialistId).ToDictionaryAsync(c => c.ChildId);
        var cards = rows.Select(t =>
        {
            var last = t.Messages.OrderBy(m => m.SentAt).ThenBy(m => m.MessageId).LastOrDefault();
            var c = care.GetValueOrDefault(t.ChildId);
            var at = c != null && c.UpdatedAt > t.UpdatedAt ? c.UpdatedAt : t.UpdatedAt;
            return new ThreadCard(t.ClientId!, t.Child.ClientId, t.Child.Name, SessionParent.Of(t.Child.Family.User, t.Child.Family), last?.Body, last?.UserId == me.UserId, Local(at), MessagingService.UnreadBySpecialist(t, me), c?.Status);
        }).OrderByDescending(c => c.IsOpen).ThenByDescending(c => c.At).ToList();

        if (booking != null && thread == null)
        {
            var child = await db.Bookings.Where(b => b.ClientId == booking && b.SpecialistId == me.SpecialistId).Select(b => b.Child.ClientId).FirstOrDefaultAsync();
            thread = cards.FirstOrDefault(c => c.ChildId == child)?.Id;
        }
        var open = cards.FirstOrDefault(c => c.Id == thread) ?? (thread == null ? cards.FirstOrDefault() : null);
        if (open == null) return new(cards, null, [], null);
        var talk = rows.First(t => t.ClientId == open.Id);
        var lines = talk.Messages.OrderBy(m => m.SentAt).ThenBy(m => m.MessageId).Select(m => new TalkLine(m.UserId == me.UserId, m.User.FullName, m.Body, Local(m.SentAt))).ToList();
        if (!about) return new(cards, open, lines, null);

        var (next, last) = await SessionsOfAsync(me, open.ChildId);
        var toReview = 0;
        if (open.Care == "active")
        {
            var done = (SpecialistDirectory.ParseObject(talk.DataJson)["reviews"] as JsonArray)?.OfType<JsonObject>().Select(r => Str(r, "recordId") + Str(r, "recordFingerprint")).ToHashSet() ?? [];
            toReview = (await SharedAsync(me)).GetValueOrDefault(open.ChildId)?.Count(e => !done.Contains(e.Id + e.Fingerprint)) ?? 0;
        }
        return new(cards, open, lines, new(open.Id, open.Child, Words.Age(talk.Child.DateOfBirth), open.Parent, open.Care,
            care.GetValueOrDefault(talk.ChildId)?.RespondedAt is { } since ? Local(since) : null, toReview, next, last, true));
    }
}
