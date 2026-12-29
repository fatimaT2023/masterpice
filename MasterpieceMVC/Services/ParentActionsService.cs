using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <summary>One thing to choose on a card: a free time, a specialist or a vaccine.</summary>
public record RafiqPick(string Value, string Label, bool On = false);

/// <summary>An action Rafiq prepared (Views/Parent/_RafiqCard.cshtml). Nothing is saved until the parent presses its button.</summary>
/// <param name="Text">The words to save or send; the parent can change them. Empty: the card has no text box.</param>
/// <param name="Picks">What to choose from: several for vaccines, one for the rest.</param>
/// <param name="Day">The date of a vaccine.</param>
public record RafiqCard(string Kind, bool Arabic, string ChildId, string Id, string Title, string Detail, string Button,
    string? Text = null, string TextLabel = "", int TextMax = 0, string PicksLabel = "", IReadOnlyList<RafiqPick>? Picks = null,
    bool Online = false, bool InPerson = false, bool Worry = false, DateOnly? Day = null, DateOnly? Born = null)
{
    public string T(string english, string arabic) => Arabic ? arabic : english;
}

/// <summary>
/// What a family can ask Rafiq to do in the chat: keep a note, ask for an appointment, write to their specialist, record a vaccine.
///  - The model only reads the sentence and says what is meant. The specialists, free times, conversations and vaccines on the
///    card come from the database.
///  - The card is saved by the same services as the normal pages, so every rule (who may open the child, free times,
///    accepted follow-up) is checked again there.
///  - Without a model, clear sentences still work by their words.
/// </summary>
public partial class ParentActionsService(ApplicationDbContext db, BookingService bookings, MessagingService messaging, ChildRecordService records,
    AiAssistantService assistant, AiToolsService tools)
{
    public const string Source = "action";
    private const int DailyUses = 40, Shown = 3, TimesShown = 6, MaxNote = 1000;
    private static readonly string[] Kinds = ["note", "booking", "message", "vaccine"];

    public record Prepared(string Text, List<RafiqCard> Cards, string? Label = null, string? Href = null)
    {
        /// <summary>What the conversation keeps. The card itself is not kept, so its words would point at nothing later.</summary>
        public string Kept => Cards.Count == 0 ? Text : Cards[0].T("I prepared a card for you to confirm.", "جهّزت لكم بطاقة لتأكدوها.");
    }
    public record Done(int Status, string Text, string? Label = null, string? Href = null);

    private record Wish(string Kind, string Text, string[] Who, string Specialty, DateOnly? Day, TimeOnly? Time, bool Worry, List<string> Vaccines);

    // ================= understanding =================

    /// <summary>The cards for this sentence, or null when it is a question for the chat.</summary>
    public async Task<Prepared?> PrepareAsync(ApplicationUser me, Child child, string text, CancellationToken cancel)
    {
        var q = Fold(text);
        if (child.ArchivedAt != null || QuestionStart().IsMatch(q) || !(Cue().IsMatch(q) || Told().IsMatch(q))) return null;
        var vaccines = await db.Vaccines.AsNoTracking().Where(v => !v.IsHidden && (v.BornFrom == null || v.BornFrom <= child.DateOfBirth)).OrderBy(v => v.DueAgeMonths).ThenBy(v => v.VaccineId).ToListAsync(cancel);
        var specialties = await db.Specialties.AsNoTracking().OrderBy(s => s.SpecialtyId).ToListAsync(cancel);
        var wish = (tools.Use(me.Id, "act", DailyUses) ? await UnderstandAsync(text, vaccines, specialties, cancel) : null) ?? ByWords(text, q, vaccines, specialties);
        var arabic = AiAssistantService.IsArabic(text);
        return wish.Kind switch
        {
            "note" => Note(child, wish, arabic),
            "booking" => await BookingAsync(child, wish, arabic),
            "message" => await MessageAsync(me, child, wish, arabic),
            "vaccine" => await VaccineAsync(child, wish, vaccines, arabic),
            _ => null
        };
    }

    private async Task<Wish?> UnderstandAsync(string text, List<Vaccine> vaccines, List<Specialty> specialties, CancellationToken cancel)
    {
        var now = AiAssistantService.JordanNow();
        var system = $"""
            A parent in Jordan writes one sentence to a child-development site, in Jordanian Arabic or English. Say what they want. You never carry out anything.
            intent:
            - note: they tell something their child did or that happened today, or ask to save or write down a note. No question in it.
            - booking: they ask for a new appointment, session or specialist.
            - message: they ask to send, write or tell something to their specialist or doctor on the site.
            - vaccine: they say the child was given a vaccine.
            - question: everything else: any question, any request for advice, and cancelling, changing or paying for an appointment.
            If the sentence both tells something and asks what to do, it is a question.
            Fields ("" when the sentence does not give them, never guess):
            - text: for note, what happened, in the parent's own words and language, without "save" or "write down". For message, the message to the
              specialist, as the parent would write it, using only what they said. For booking, the reason for the visit in the parent's words. Otherwise "".
            - who: the specialist's name as written, without a title. who2: the same name in the other script (لينا → Lina).
            - specialty: the key that fits the kind of specialist or the worry they name: {string.Join(", ", specialties.Select(s => s.SpecialtyKey + " = " + s.NameEn))}.
            - date: yyyy-MM-dd and time: HH:mm (24h). Now it is {now.ToString("dddd yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}. A weekday in a booking is the next one; a vaccine or a note is today or earlier.
            - worry: true only when a note tells about something that worries the parent.
            - vaccines: the keys the parent means. "The 4-month vaccine" means every key of 4 months.
              {string.Join("; ", vaccines.Select(v => $"{v.ScheduleKey} = {v.NameEn}, {v.NameAr}, at {v.DueAgeMonths} months"))}
            """;
        static JsonObject One() => new() { ["type"] = "string" };
        static JsonObject OneOf(IEnumerable<string> values) => new() { ["type"] = "string", ["enum"] = AiToolsService.Array(values) };
        var fields = new JsonObject
        {
            ["intent"] = OneOf([.. Kinds, "question"]), ["text"] = One(), ["who"] = One(), ["who2"] = One(),
            ["specialty"] = OneOf(["", .. specialties.Select(s => s.SpecialtyKey)]), ["date"] = One(), ["time"] = One(),
            ["worry"] = new JsonObject { ["type"] = "boolean" },
            ["vaccines"] = new JsonObject { ["type"] = "array", ["items"] = OneOf(vaccines.Select(v => v.ScheduleKey)), ["maxItems"] = 8 }
        };
        var schema = new JsonObject { ["type"] = "object", ["properties"] = fields, ["required"] = AiToolsService.Array(fields.Select(f => f.Key)) };
        var (json, _) = await assistant.AskJsonAsync(system, text, schema, 500, cancel, useLocal: false);
        if (json == null) return null;

        string Get(string key) => AiToolsService.Text(json[key]);
        DateOnly? day = DateOnly.TryParseExact(Get("date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
        TimeOnly? time = TimeOnly.TryParseExact(Get("time"), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
        // A model likes to fill every field: a day or an hour the parent did not write is not used.
        var q = Fold(text);
        if (!DayWord().IsMatch(q)) day = null;
        if (!HourWord().IsMatch(q)) time = null;
        var said = Own(Get("text"), text);
        if (said == "" && Get("intent") == "note") said = Save().Replace(text, "", 1).TrimStart(' ', ':', '،', ',');
        if (Get("intent") == "booking" && PlainRequest().IsMatch(Fold(said))) said = "";   // "I want an appointment" is not a reason
        return new Wish(Get("intent"), said, [Get("who"), Get("who2")], Get("specialty"), day, time,
            json["worry"] is JsonValue w && w.TryGetValue<bool>(out var worry) && worry, AiToolsService.List(json["vaccines"], 8, 40));
    }

    // Only the parent's own words may be saved as a note: a sentence with much that they did not write is dropped.
    private static string Own(string said, string written)
    {
        var all = Fold(written);
        var words = Fold(said).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length > 2).ToList();
        return words.Count > 0 && words.Count(w => all.Contains(w)) >= words.Count * .6 ? said : "";
    }

    // When no model answers: clear words only. Telling something ("today she said...") needs a model, because it may hide a question.
    private static Wish ByWords(string text, string q, List<Vaccine> vaccines, List<Specialty> specialties)
    {
        var kind = text.Contains('?') || text.Contains('؟') ? "question"
            : VaccineWord().IsMatch(q) && Given().IsMatch(q) ? "vaccine"
            : Send().IsMatch(q) && SpecialistWord().IsMatch(q) ? "message"
            : VisitWord().IsMatch(q) && Want().IsMatch(q) && !Undo().IsMatch(q) ? "booking"
            : Save().IsMatch(q) ? "note" : "question";
        var specialty = specialties.FirstOrDefault(s => Fold(s.NameAr + " " + s.NameEn).Split(' ', '&').Select(w => w.TrimStart('و'))
            .Where(w => w.Length > 2 && w is not ("اخصائي" or "اطفال" or "طفل" or "child" or "specialist" or "family")).Any(w => q.Contains(w)));
        return new Wish(kind, kind == "note" ? Save().Replace(text, "", 1).TrimStart(' ', ':', '،', ',') : "", q.Split(' '), specialty?.SpecialtyKey ?? "", null, null, false, AtAge(q, vaccines));
    }

    // "مطعوم الـ4 أشهر": every vaccine of that age.
    private static List<string> AtAge(string q, List<Vaccine> vaccines)
    {
        var m = AgeWord().Match(q);
        int? months = m.Success ? int.Parse(m.Groups[1].Value) * (m.Groups[2].Value is "سنه" or "سنين" or "سنوات" or "year" ? 12 : 1)
            : q.Contains("شهرين") ? 2 : q.Contains("سنه ونص") ? 18 : q.Contains("السنه") ? 12 : null;
        return vaccines.Where(v => v.DueAgeMonths == months).Select(v => v.ScheduleKey).ToList();
    }

    // ================= the four cards =================

    private static string NewId() => "rq_" + Guid.NewGuid().ToString("N");

    private static Prepared Note(Child child, Wish wish, bool ar)
    {
        var name = AiAssistantService.FirstName(child);
        return new Prepared(wish.Text == "" ? ar ? "اكتبوا شو صار، وبعدها احفظوا:" : "Write what happened, then save it:"
            : ar ? "كتبتها عنكم. اقرؤوها، وغيّروا اللي بدكم، وبعدها احفظوها:" : "I wrote it down for you. Read it, change what you like, then save it:",
        [
            new RafiqCard("note", ar, child.ClientId, NewId(), ar ? "ملاحظة عن " + name : "A note about " + name,
                ar ? "بتنحفظ بسجل النمو، وبتشوفها العيلة اللي بتتابع " + name + "." : "It goes to the growth journal, where the family members who follow " + name + " can read it.",
                ar ? "احفظوا الملاحظة" : "Save the note", AiToolsService.Clip(wish.Text, MaxNote), ar ? "الملاحظة" : "The note", MaxNote, Worry: wish.Worry)
        ]);
    }

    private async Task<Prepared> BookingAsync(Child child, Wish wish, bool ar)
    {
        var (name, page) = (AiAssistantService.FirstName(child), ar ? "كل المختصين" : "All specialists");
        var all = await db.Specialists.AsNoTracking().Include(s => s.User).Include(s => s.Specialty)
            .Where(s => s.VerificationStatus == "approved" && s.User.Status == "active").ToListAsync();
        var named = all.Where(s => Named(s, wish.Who)).ToList();
        var fitting = named.Count > 0 ? named : all.Where(s => wish.Specialty == "" || s.Specialty.SpecialtyKey == wish.Specialty).ToList();
        if (fitting.Count == 0)
            return new Prepared(ar ? "ما في هلّق مختص بهالتخصص على رفيق. شوفوا باقي المختصين." : "There is no specialist in this field on Rafiq right now. Have a look at the others.", [], page, "Specialists");

        // A family has one open request with a specialist at a time (BookingService.RequestAsync).
        var now = DateTime.Now;
        var waiting = (await db.Bookings.AsNoTracking().Where(b => b.ChildId == child.ChildId && b.Status == BookingService.Requested).ToListAsync())
            .Where(b => b.SessionDate.ToDateTime(b.SessionTime) > now).Select(b => b.SpecialistId).ToHashSet();
        var today = DateOnly.FromDateTime(now);
        var days = wish.Day is { } asked && asked > today ? Math.Min(asked.DayNumber - today.DayNumber + 7, 180) : 14;

        var found = new List<(Specialist Who, List<DateTime> Times)>();
        foreach (var s in fitting.Where(s => !waiting.Contains(s.SpecialistId)))
        {
            var free = (await bookings.FreeTimesAsync(s.SpecialistId, 0, days)).SelectMany(d => d.Times.Select(t => d.Day.ToDateTime(t))).ToList();
            if (free.Count > 0) found.Add((s, Best(free, wish)));
        }
        if (found.Count == 0)
            return fitting.All(s => waiting.Contains(s.SpecialistId))
                ? new Prepared(ar ? $"عندكم طلب لسا بينتظر الرد لـ {name}. شوفوه بالمواعيد." : $"A request for {name} is still waiting for an answer. You can see it in Appointments.", [], ar ? "المواعيد" : "Appointments", "Bookings")
                : new Prepared(ar ? "ما في أوقات فاضية قريبة. شوفوا باقي المختصين." : "There are no free times soon. Have a look at the other specialists.", [], page, "Specialists");

        var shown = found.OrderBy(f => wish.Day is { } day && f.Times.All(t => DateOnly.FromDateTime(t) != day)).ThenBy(f => f.Times[0]).Take(Shown).ToList();
        var missed = wish.Day is { } want && shown.All(f => f.Times.All(t => DateOnly.FromDateTime(t) != want));
        var intro = (missed ? ar ? "ما في وقت فاضي بهاليوم. هاي أقرب الأوقات. " : "No time is free on that day. These are the nearest. " : "")
            + (ar ? "اختاروا الوقت اللي بناسبكم. ما في دفع هلّق: بتدفعوا بعد ما المختص يقبل." : "Choose the time that suits you. Nothing to pay now: you pay after the specialist accepts.");
        return new Prepared(intro, shown.Select(f => new RafiqCard("booking", ar, child.ClientId, NewId(), f.Who.User.FullName,
            (ar ? f.Who.Specialty.NameAr : f.Who.Specialty.NameEn) + " · " + f.Who.SessionFee.ToString("0.##", CultureInfo.InvariantCulture) + (ar ? " د.أ للجلسة" : " JOD a session"),
            ar ? "ابعتوا الطلب" : "Send the request", AiToolsService.Clip(wish.Text, 500), ar ? "سبب الزيارة (اختياري)" : "Reason for the visit (optional)", 500,
            ar ? "الأوقات الفاضية" : "Free times",
            f.Times.Select(t => new RafiqPick(f.Who.ClientId + "|" + t.ToString("yyyy-MM-dd|HH:mm", CultureInfo.InvariantCulture), When(t, ar), Exactly(t, wish))).ToList(),
            f.Who.OffersOnline, f.Who.OffersInPerson)).ToList(), page, "Specialists");
    }

    private static bool Exactly(DateTime t, Wish wish) => wish.Day == DateOnly.FromDateTime(t) && wish.Time == TimeOnly.FromDateTime(t);

    // The asked day first (and the asked hour), otherwise the nearest days, a few times of each.
    private static List<DateTime> Best(List<DateTime> free, Wish wish)
    {
        var onDay = wish.Day is { } day ? free.Where(t => DateOnly.FromDateTime(t) == day).ToList() : [];
        if (onDay.Count > 0)
            return onDay.OrderBy(t => wish.Time is { } hour ? Math.Abs((t.TimeOfDay - hour.ToTimeSpan()).TotalMinutes) : 0).Take(TimesShown).Order().ToList();
        var from = wish.Day is { } far && free.Any(t => DateOnly.FromDateTime(t) > far) ? free.Where(t => DateOnly.FromDateTime(t) > far) : free;
        return from.GroupBy(t => t.Date).Take(2).SelectMany(g => g.Take(TimesShown / 2)).ToList();
    }

    private async Task<Prepared> MessageAsync(ApplicationUser me, Child child, Wish wish, bool ar)
    {
        var name = AiAssistantService.FirstName(child);
        var open = await messaging.ForParent(me.Id).AsNoTracking().Include(t => t.Specialist).ThenInclude(s => s.User)
            .Where(t => t.ChildId == child.ChildId && t.Specialist.VerificationStatus == "approved" && t.Specialist.User.Status == "active"
                && db.CareConnections.Any(c => c.ChildId == t.ChildId && c.SpecialistId == t.SpecialistId && c.Status == "active"))
            .OrderByDescending(t => t.UpdatedAt).ToListAsync();
        if (open.Count == 0)
            return new Prepared(ar ? $"لسا ما في مختص بيتابع {name} بالرسائل. اطلبوا متابعة من مختص شافكم، ولما يقبل بتقدروا تراسلوه."
                : $"No specialist follows {name} in Messages yet. Ask one who has seen you for follow-up; when they accept, you can write to them.", [], ar ? "الرسائل" : "Messages", "Messages");
        var named = open.Where(t => Named(t.Specialist, wish.Who)).ToList();
        var to = (named.Count > 0 ? named : open).Take(6).ToList();
        return new Prepared(wish.Text == "" ? ar ? "اكتبوا الرسالة هون، وبعدها ابعتوها:" : "Write the message here, then send it:"
            : ar ? "جهّزت الرسالة. اقرؤوها قبل ما تبعتوها:" : "The message is ready. Read it before you send it:",
        [
            new RafiqCard("message", ar, child.ClientId, NewId(), to.Count == 1 ? (ar ? "رسالة إلى " : "Message to ") + to[0].Specialist.User.FullName : ar ? "رسالة للمختص" : "Message to a specialist",
                (ar ? "عن " : "About ") + name, ar ? "ابعتوا الرسالة" : "Send the message", AiToolsService.Clip(wish.Text, MessagingService.MaxMessageLength), ar ? "الرسالة" : "The message",
                MessagingService.MaxMessageLength, ar ? "لمين؟" : "To whom?", to.Select(t => new RafiqPick(t.ClientId!, t.Specialist.User.FullName, to.Count == 1)).ToList())
        ]);
    }

    private async Task<Prepared> VaccineAsync(Child child, Wish wish, List<Vaccine> all, bool ar)
    {
        var (name, page) = (AiAssistantService.FirstName(child), ar ? "صفحة الصحة" : "Health page");
        var saved = await SavedVaccinesAsync(child);
        var age = AiAssistantService.AgeMonths(child);
        var meant = all.Where(v => wish.Vaccines.Contains(v.ScheduleKey)).ToList();
        var open = meant.Where(v => !saved.Contains(v.VaccineId)).ToList();
        if (meant.Count > 0 && open.Count == 0)
            return new Prepared(ar ? $"هاد مسجّل أصلًا بسجل {name}. ما في داعي نعيده." : $"This is already in {name}'s record. There is no need to add it again.", [], page, "Health");
        // No vaccine named: what this child may have had by now and is not in the record, the latest ages first.
        var clear = open.Count > 0;
        if (!clear) open = all.Where(v => !saved.Contains(v.VaccineId) && v.DueAgeMonths <= age).OrderByDescending(v => v.DueAgeMonths).Take(8).OrderBy(v => v.DueAgeMonths).ToList();
        if (open.Count == 0) return new Prepared(ar ? $"كل مطاعيم عمر {name} مسجّلة عنا." : $"All the vaccines for {name}'s age are already recorded.", [], page, "Health");
        var today = DateOnly.FromDateTime(DateTime.Now);
        var day = wish.Day is { } d && d <= today && d >= child.DateOfBirth ? d : today;
        var early = clear && open.Any(v => v.DueAgeMonths > age + 1);
        return new Prepared((early ? ar ? "انتبهوا، هاد مطعوم لعمر أكبر بالعادة. " : "Note that this vaccine is usually for an older age. " : "")
            + (ar ? "تأكدوا من دفتر المطاعيم، وبعدها سجّلوا:" : "Check with the vaccination card, then record it:"),
        [
            new RafiqCard("vaccine", ar, child.ClientId, NewId(), ar ? "مطاعيم " + name : name + "'s vaccines",
                ar ? "علّموا بس على اللي انعطى." : "Tick only what was given.", ar ? "سجّلوا المطاعيم" : "Record the vaccines",
                PicksLabel: ar ? "المطاعيم" : "Vaccines", Picks: open.Select(v => new RafiqPick(v.ScheduleKey, ar ? v.NameAr : v.NameEn, clear)).ToList(), Day: day, Born: child.DateOfBirth)
        ]);
    }

    private async Task<HashSet<int>> SavedVaccinesAsync(Child child) =>
        (await db.ChildVaccinations.AsNoTracking().Where(v => v.ChildId == child.ChildId && v.DeletedAt == null && v.VaccineId != null).Select(v => v.VaccineId!.Value).ToListAsync()).ToHashSet();

    // ================= the parent pressed the button =================

    public async Task<Done> DoAsync(ApplicationUser me, Child child, string? kind, string? id, bool ar, string? text, string[] picks, string? type, bool worry, string? day)
    {
        if (id == null || !CardId().IsMatch(id) || !Kinds.Contains(kind)) return new Done(400, ar ? "ما قدرنا نقرأ الطلب. جرّبوا مرة ثانية." : "The request could not be read. Try again.");
        if (child.ArchivedAt != null) return new Done(400, ar ? "ملف هالطفل بالأرشيف." : "This child's profile is archived.");
        text = (text ?? "").Trim();
        var name = AiAssistantService.FirstName(child);
        Done done;
        switch (kind)
        {
            case "note":
            {
                if (text.Length is 0 or > MaxNote) return new Done(400, ar ? "اكتبوا الملاحظة." : "Write the note.");
                var r = await records.SaveRecordAsync(me, child, "observation", new JsonObject { ["id"] = id, ["type"] = worry ? "concern" : "observation", ["text"] = text });
                done = new Done(r.Status, r.Status == 200 ? ar ? $"انحفظت الملاحظة بسجل نمو {name}. افتحوا السجل لتشوفوا رد رفيق عليها." : $"The note is in {name}'s growth journal. Open it to read Rafiq's answer." : Say(r.Message, ar),
                    ar ? "سجل النمو" : "Growth journal", "Milestones");
                break;
            }
            case "booking":
            {
                var slot = (picks.FirstOrDefault() ?? "").Split('|');
                if (slot.Length != 3 || !TimeOnly.TryParseExact(slot[2], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)) return new Done(400, ar ? "اختاروا وقت." : "Choose a time.");
                if (type is not ("online" or "in-person")) return new Done(400, ar ? "اختاروا أونلاين أو بالعيادة." : "Choose online or at the clinic.");
                // Only the services behind the booking page decide whether this time can be asked for.
                var r = await bookings.ParentSaveAsync(me, new JsonObject
                {
                    ["id"] = id, ["childId"] = child.ClientId, ["specialistId"] = slot[0], ["date"] = slot[1], ["time"] = BookingService.TimeText(time), ["consultationType"] = type, ["reason"] = text
                });
                done = new Done(r.Status, r.Status == 200 ? ar ? "انبعت الطلب للمختص. بيوصلكم إشعار لما يرد." : "The request was sent to the specialist. You get a notification when they answer." : Say(r.Message, ar),
                    ar ? "المواعيد" : "Appointments", "Bookings");
                break;
            }
            case "message":
            {
                if (picks.Length != 1) return new Done(400, ar ? "اختاروا لمين الرسالة." : "Choose who the message is for.");
                if (text.Length == 0) return new Done(400, ar ? "اكتبوا الرسالة." : "Write the message.");
                if (!await messaging.ForParent(me.Id).AnyAsync(t => t.ClientId == picks[0] && t.ChildId == child.ChildId)) return new Done(403, Say(null, ar));
                var r = await messaging.SendAsync(me, null, picks[0], new JsonObject { ["id"] = id, ["text"] = text });
                done = new Done(r.Status, r.Status == 200 ? ar ? "انبعتت الرسالة." : "The message was sent." : Say(r.Message, ar), ar ? "الرسائل" : "Messages", "Messages?thread=" + Uri.EscapeDataString(picks[0]));
                break;
            }
            default:
            {
                var saved = await SavedVaccinesAsync(child);
                var chosen = await db.Vaccines.AsNoTracking().Where(v => picks.Contains(v.ScheduleKey)).OrderBy(v => v.DueAgeMonths).ToListAsync();
                if (chosen.Count == 0) return new Done(400, ar ? "علّموا على مطعوم واحد على الأقل." : "Tick at least one vaccine.");
                foreach (var v in chosen.Where(v => !saved.Contains(v.VaccineId)))
                {
                    var r = await records.SaveRecordAsync(me, child, "vaccine", new JsonObject { ["id"] = id + "_" + v.ScheduleKey, ["name"] = v.NameEn, ["scheduleKey"] = v.ScheduleKey, ["date"] = day });
                    if (r.Status != 200) return new Done(r.Status, Say(r.Message, ar));
                }
                done = new Done(200, (ar ? "تسجّل: " : "Recorded: ") + string.Join(ar ? "، " : ", ", chosen.Select(v => ar ? v.NameAr : v.NameEn)) + ".", ar ? "صفحة الصحة" : "Health page", "Health");
                break;
            }
        }
        if (done.Status == 200) await assistant.KeepAsync(me, child, id, "✓ " + done.Text, Source);
        return done;
    }

    // The refusals of the services, in the language of the chat.
    private static string Say(string? message, bool ar) => !ar ? message ?? "This did not work. Try again." : message switch
    {
        "This time was just booked. Please choose another time." => "هالوقت انحجز قبل شوي. اختاروا وقت ثاني.",
        "Choose a time in the future." => "هالوقت راح. اختاروا وقت جاي.",
        "The specialist is not available at this time. Choose one of the shown times." => "المختص مش فاضي بهالوقت. اختاروا وقت ثاني.",
        "Choose a session type this specialist offers." => "المختص ما بيقدّم هالنوع من الجلسات. اختاروا النوع الثاني.",
        "This specialist is not available for requests." or "This specialist is not currently available for messages." => "المختص مش متاح هلّق.",
        "Messaging is available after the specialist accepts follow-up." => "بتقدروا تراسلوه بعد ما يقبل المتابعة.",
        "Choose a valid date that is not in the future." => "اختاروا تاريخ اليوم أو قبله.",
        "The record date must be on or after your child’s birth date." => "التاريخ قبل ميلاد الطفل. تأكدوا منه.",
        not null when message.StartsWith("You already have a pending request") => "عندكم طلب لسا بينتظر الرد مع هالمختص.",
        _ => "ما زبطت. جرّبوا مرة ثانية."
    };

    // ================= words =================

    private static string When(DateTime t, bool ar)
    {
        var (day, time) = (Words.Day(DateOnly.FromDateTime(t)), Words.Time(TimeOnly.FromDateTime(t)));
        return ar ? day.Arabic + " · " + time.Arabic : day.English + " · " + time.English;
    }

    private static bool Named(Specialist s, string[] who)
    {
        var name = Fold(s.User.FullName).Split(' ');
        return who.SelectMany(w => Fold(w).Split(' ')).Where(w => w.Length > 2 && w is not ("دكتور" or "دكتوره" or "الدكتور" or "الدكتوره")).Any(w => name.Contains(w));
    }

    private static string Fold(string text) => StaffAssistantService.Fold(StaffAssistantService.Digits(Marks().Replace(text, "")));

    // All of these run on folded text: no vowel marks, أإآ→ا, ى→ي, ة→ه, small letters.
    [GeneratedRegex("[\u064B-\u0652\u0640]")] private static partial Regex Marks();
    [GeneratedRegex(@"^(كيف|وين|شو|ليش|متي|ايمتي|هل|قديش|كم|مين|how|where|what|why|when|who|is|does|should)\b")] private static partial Regex QuestionStart();
    [GeneratedRegex(@"سجل|احفظ|دون|اكتب|احجز|حجز|موعد|جلسه|اخصائي|مختص|رساله|احك|خبر|ابع[تث]|ارسل|مطعوم|مطاعيم|تطعيم|تطعم|لقاح|\b(save|note|write|record|book|appointment|session|specialist|message|send|tell|vaccin\w*|shots?|jab)\b")] private static partial Regex Cue();
    [GeneratedRegex(@"^(اليوم|مبارح|امبارح|هلا|هلق|هسا|قبل شوي|today|yesterday|just now|this morning)\b|اول مره|لاول|first time")] private static partial Regex Told();
    [GeneratedRegex(@"مطعوم|مطاعيم|تطعيم|تطعم|لقاح|vaccin|\bshot")] private static partial Regex VaccineWord();
    [GeneratedRegex(@"اخ[ذد]|تطعم|سجل|\b(took|got|had|given|record)\b")] private static partial Regex Given();
    [GeneratedRegex(@"احك|خبر|ابع[تث]|ارسل|رساله|\b(tell|send|message|write)\b")] private static partial Regex Send();
    [GeneratedRegex(@"دكتور|اخصائي|مختص|معالج|\b(dr|doctor|specialist|therapist)\b")] private static partial Regex SpecialistWord();
    [GeneratedRegex(@"موعد|جلسه|اخصائي|مختص|\b(appointment|session|specialist)\b")] private static partial Regex VisitWord();
    [GeneratedRegex(@"بدي|بدنا|احجز|\b(want|need|book)\b")] private static partial Regex Want();
    [GeneratedRegex(@"الغي|الغاء|اجل|غير|اد[فق]ع|cancel|change|move|pay")] private static partial Regex Undo();
    [GeneratedRegex(@"^\s*(سجّ?ل(ي|وا|لي)?|احفظ(ي|وا|لي)?|اكتب(ي|وا|لي)?|save|note|write down)\b\s*(ملاحظة|عندك|(a |this )?note)?", RegexOptions.IgnoreCase)] private static partial Regex Save();
    [GeneratedRegex(@"\d|اليوم|مبارح|بكر|غدا|احد|اثنين|ثلاث|اربعا|خميس|جمعه|سبت|اسبوع|today|yesterday|tomorrow|tonight|week|(sun|mon|tues|wednes|thurs|fri|satur)day")] private static partial Regex DayWord();
    [GeneratedRegex(@"\d|ساعه|o'clock|noon")] private static partial Regex HourWord();
    [GeneratedRegex(@"^(بدي|بدنا|احجز|حجز|i want|i need|we want|we need|book)\b(?!.*(لان|عشان|مشان|because|for (my|his|her|the)|about))")] private static partial Regex PlainRequest();
    [GeneratedRegex(@"(\d{1,2})\s*(شهر|اشهر|شهور|month|سنه|سنين|سنوات|year)")] private static partial Regex AgeWord();
    [GeneratedRegex("^rq_[0-9a-f]{32}$")] private static partial Regex CardId();
}
