using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <summary>The public profile as the form sends it.</summary>
public class ProfileInput
{
    public string? Bio { get; set; }
    public int? Experience { get; set; }
    public decimal? Fee { get; set; }
    public List<string> Types { get; set; } = [];
    public List<string> Languages { get; set; } = [];
    public string? Approach { get; set; }
    public string? FirstSession { get; set; }
    public string? AgeGroups { get; set; }
    public string? Duration { get; set; }
    public string? Clinic { get; set; }
    public string? Cancellation { get; set; }
    public string? Photo { get; set; }
    public IFormFile? Upload { get; set; }
    public bool RemovePhoto { get; set; }
    public string? Video { get; set; }
    public List<CertificateInput> Certificates { get; set; } = [];
}

public class CertificateInput
{
    public string? Title { get; set; }
    public string? Url { get; set; }
    /// <summary>A picture of the certificate, instead of a link.</summary>
    public IFormFile? File { get; set; }
    public bool Remove { get; set; }
    public bool IsEmpty => Remove || string.IsNullOrWhiteSpace(Title) && string.IsNullOrWhiteSpace(Url) && File == null;
}

/// <param name="Page">The profile as families see it now.</param>
/// <param name="Again">The form came back with a problem, so its parts are open.</param>
public record ProfileModel(Specialist Me, ProfileInput Form, PublicProfileModel Page, bool Again);

public class DayInput
{
    public bool On { get; set; }
    public string? Start { get; set; }
    public string? End { get; set; }
}

public class HoursInput
{
    public int Minutes { get; set; } = 60;
    /// <summary>Sunday first, as in <see cref="DayOfWeek"/>.</summary>
    public DayInput[] Days { get; set; } = [];
}

public record HoursModel(HoursInput Form, bool Saved, List<(DateOnly Day, List<TimeOnly> Times)> Free);

public record EarningRow(DaySession Session, decimal Paid, decimal Commission, decimal Net, bool Transferred, DateTime? TransferredAt);

/// <param name="Coming">Paid sessions that have not taken place yet.</param>
public record EarningsModel(string Filter, string? Search, List<EarningRow> Rows, bool More, int All, int WaitingCount, int SentCount, decimal Total, decimal Waiting, decimal Sent,
    decimal Coming, int ComingCount, (DateOnly Month, decimal Net, int Count)[] Months, decimal Rate, string Currency, string? PayPalEmail, List<StatementCard> Statements);

public record SettingsModel(Specialist Me, Dictionary<string, bool> Notices);

/// <summary>The specialist's own practice: public profile, working hours, earnings and settings.</summary>
public partial class SpecialistPracticeService(ApplicationDbContext db, SpecialistDirectory directory, BookingService bookings, SpecialistPostService files, PayoutService payouts)
{
    /// <summary>What happened, in both languages.</summary>
    public record Result(bool Ok, string English, string Arabic)
    {
        public static Result Bad(string english, string arabic) => new(false, english, arabic);
    }

    public const int MaxCertificates = 6, PhotoLimit = 500 * 1024;
    public static readonly int[] SessionLengths = [30, 45, 60];

    /// <summary>The bell's subjects (SpecialistNewsService).</summary>
    public static readonly (string Key, Words Name, Words Hint, bool On)[] Notices =
    [
        ("newBooking", new("New booking requests", "طلبات حجز جديدة"), new("When a family asks for a session.", "عندما تطلب عائلة جلسة."), true),
        ("bookingChanges", new("Changes to a booking", "تغييرات على الحجز"), new("When a session is cancelled.", "عند إلغاء جلسة."), true),
        ("reminders", new("Session reminders", "تذكير بالجلسات"), new("Before a session starts.", "قبل بدء الجلسة."), true),
        ("reportFollowUp", new("Reports to write", "تقارير بانتظارك"), new("When a session still needs its report.", "عندما تبقى جلسة بلا تقرير."), true),
        ("earnings", new("Earnings", "الأرباح"), new("When a session is added to your earnings.", "عند إضافة جلسة إلى أرباحك."), false)
    ];

    [GeneratedRegex(@"^\+?[0-9][0-9 ()\-]{6,24}$")]
    private static partial Regex PhonePattern();

    private static string? Text(JsonObject? o, string key) => o?[key] is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim().Length > 0 ? s.Trim() : null;
    private static string? Clean(string? s, int max = 1500) { s = (s ?? "").Replace("\r\n", "\n").Trim(); return s.Length == 0 ? null : s.Length > max ? s[..max] : s; }

    /// <summary>A public link: https only, with no sign-in details inside.</summary>
    public static bool IsPublicLink(string? link) =>
        Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 && uri.Host.Contains('.');

    // ================= profile =================

    /// <param name="form">What was typed, when it could not be saved.</param>
    public async Task<ProfileModel> ProfileAsync(Specialist me, ProfileInput? form = null)
    {
        await db.Entry(me).Reference(s => s.Specialty).LoadAsync();
        await db.Entry(me).Collection(s => s.SpecialistLanguages).LoadAsync();
        var shown = SpecialistDirectory.ParseObject(me.ProfileJson)["publicProfile"] as JsonObject;
        var photo = Text(shown, "photo");
        var again = form != null;
        form ??= new ProfileInput
        {
            Bio = me.Bio, Experience = me.ExperienceYears, Fee = me.SessionFee,
            Types = [.. me.OffersOnline ? new[] { "online" } : [], .. me.OffersInPerson ? new[] { "in-person" } : []],
            Languages = me.SpecialistLanguages.Select(l => l.Language).ToList(),
            Approach = Text(shown, "approach"), FirstSession = Text(shown, "firstSession"), AgeGroups = Text(shown, "ageGroups"),
            Duration = Text(shown, "duration"), Clinic = Text(shown, "clinic"), Cancellation = Text(shown, "cancellation"),
            Photo = photo?.StartsWith("data:") == true ? null : photo, Video = Text(shown, "video"),
            Certificates = (shown?["certificates"] as JsonArray ?? []).OfType<JsonObject>().Select(c => new CertificateInput { Title = Text(c, "title"), Url = Text(c, "url") }).ToList()
        };
        return new(me, form, await files.BuildAsync(me, SpecialistLookService.Read(me), me.User), again);
    }

    public async Task<Result> SaveProfileAsync(Specialist me, ProfileInput form)
    {
        var bio = Clean(form.Bio, 1201) ?? "";
        if (bio.Length < 40) return Result.Bad("Write at least 40 characters about yourself.", "اكتب 40 حرفًا على الأقل عن نفسك.");
        if (bio.Length > 1200) return Result.Bad("Keep the text about you under 1200 characters.", "اجعل النص عنك أقل من 1200 حرف.");
        if (form.Experience is null or < 0 or > 60) return Result.Bad("Enter your years of experience, from 0 to 60.", "أدخل سنوات خبرتك، من 0 إلى 60.");
        if (form.Fee is null or < 1 or > 500) return Result.Bad("Enter a session fee from 1 to 500 JOD.", "أدخل سعر الجلسة، من 1 إلى 500 دينار.");
        var (online, inPerson) = (form.Types.Contains("online"), form.Types.Contains("in-person"));
        if (!online && !inPerson) return Result.Bad("Choose at least one kind of session.", "اختر نوع جلسة واحدًا على الأقل.");
        var languages = form.Languages.Select(SpecialistDirectory.LanguageCode).OfType<string>().Distinct().ToList();
        if (languages.Count == 0) return Result.Bad("Choose at least one language.", "اختر لغة واحدة على الأقل.");
        foreach (var link in new[] { form.Photo, form.Video })
            if (!string.IsNullOrWhiteSpace(link) && !IsPublicLink(link.Trim())) return Result.Bad("The photo and video links must start with https://", "يجب أن يبدأ رابط الصورة والفيديو بـ https://");
        var certificates = form.Certificates.Where(c => !c.IsEmpty).Take(MaxCertificates).ToList();
        // A certificate saved earlier may be a picture; it stays as it is.
        var profile = SpecialistDirectory.ParseObject(me.ProfileJson);
        var before = profile["publicProfile"] as JsonObject;
        var known = (before?["certificates"] as JsonArray ?? []).OfType<JsonObject>().Select(c => Text(c, "url")).OfType<string>().ToHashSet();
        if (certificates.Any(c => string.IsNullOrWhiteSpace(c.Title) || !(c.File != null || IsPublicLink(c.Url?.Trim()) || known.Contains(c.Url?.Trim() ?? ""))))
            return Result.Bad("Each certificate needs a title, and a picture or a link that starts with https://", "كل شهادة تحتاج عنوانًا، وصورة أو رابطًا يبدأ بـ https://");

        // An uploaded picture wins over a link; without either, the uploaded one from before stays.
        var old = Text(before, "photo");
        var photo = Clean(form.Photo) ?? (old?.StartsWith("data:") == true && !form.RemovePhoto ? old : null);
        if (form.Upload is { Length: > 0 } file)
        {
            if (file.Length > PhotoLimit) return Result.Bad("Choose a photo under 500 KB.", "اختر صورة أصغر من 500 كيلوبايت.");
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory);
            var bytes = memory.ToArray();
            // The first bytes say what the file really is.
            var type = bytes.AsSpan().StartsWith<byte>([0x89, 0x50, 0x4E, 0x47]) ? "png" : bytes.AsSpan().StartsWith<byte>([0xFF, 0xD8, 0xFF]) ? "jpeg"
                : bytes.Length > 12 && bytes.AsSpan().StartsWith("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8) ? "webp" : null;
            if (type == null) return Result.Bad("Choose a PNG, JPEG or WebP photo.", "اختر صورة بصيغة PNG أو JPEG أو WebP.");
            photo = $"data:image/{type};base64,{Convert.ToBase64String(bytes)}";
        }

        foreach (var c in certificates.Where(c => c.File != null))
        {
            var (name, problem) = await files.StorePictureAsync(me.SpecialistId, c.File!);
            if (problem != null) return problem;
            c.Url = CertificateUrl(me, name!);
        }

        me.Bio = bio;
        me.ExperienceYears = form.Experience.Value;
        me.SessionFee = form.Fee.Value;
        me.OffersOnline = online;
        me.OffersInPerson = inPerson;
        me.UpdatedAt = DateTime.UtcNow;
        profile["publicProfile"] = new JsonObject
        {
            ["photo"] = photo ?? "", ["video"] = Clean(form.Video) ?? "", ["approach"] = Clean(form.Approach) ?? "", ["ageGroups"] = Clean(form.AgeGroups) ?? "",
            ["firstSession"] = Clean(form.FirstSession) ?? "", ["duration"] = Clean(form.Duration) ?? "", ["clinic"] = Clean(form.Clinic) ?? "", ["cancellation"] = Clean(form.Cancellation) ?? "",
            ["certificates"] = new JsonArray(certificates.Select(c => (JsonNode)new JsonObject { ["title"] = Clean(c.Title, 160), ["url"] = c.Url!.Trim() }).ToArray())
        };
        me.ProfileJson = profile.ToJsonString();

        var mine = await db.SpecialistLanguages.Where(l => l.SpecialistId == me.SpecialistId).ToListAsync();
        db.SpecialistLanguages.RemoveRange(mine.Where(l => !languages.Contains(l.Language)));
        db.SpecialistLanguages.AddRange(languages.Where(l => mine.All(x => x.Language != l)).Select(l => new SpecialistLanguage { SpecialistId = me.SpecialistId, Language = l }));
        await db.SaveChangesAsync();
        // Pictures of certificates that are no longer on the profile.
        foreach (var gone in known.Except(certificates.Select(c => c.Url!.Trim())).Where(PublicProfileModel.IsCertificatePicture)) files.DropPicture(me.SpecialistId, gone[(gone.LastIndexOf('/') + 1)..]);
        return new(true, "Saved. Families see your new profile now.", "حُفظ ملفك. تراه العائلات الآن بشكله الجديد.");
    }

    public static string CertificateUrl(Specialist s, string file) => $"/files/certificate/{Uri.EscapeDataString(s.ClientId)}/{file}";

    // ================= working hours =================

    public async Task<HoursModel> HoursAsync(Specialist me, HoursInput? form = null)
    {
        var rows = await db.SpecialistAvailabilities.AsNoTracking().Where(a => a.SpecialistId == me.SpecialistId).ToListAsync();
        form ??= new HoursInput
        {
            Minutes = rows.Count > 0 ? rows[0].SlotMinutes : 60,
            Days = Enumerable.Range(0, 7).Select(d =>
            {
                var row = rows.FirstOrDefault(a => (int)a.DayOfWeek == d);
                // Before the first save: Sunday to Thursday, 9 to 5.
                return new DayInput { On = rows.Count > 0 ? row != null : d < 5, Start = Clock(row?.StartTime ?? new(9, 0)), End = Clock(row?.EndTime ?? new(17, 0)) };
            }).ToArray()
        };
        return new(form, rows.Count > 0, (await bookings.FreeTimesAsync(me.SpecialistId, 0)).Take(4).ToList());
    }

    private static string Clock(TimeOnly t) => t.ToString("HH:mm", CultureInfo.InvariantCulture);

    public async Task<Result> SaveHoursAsync(Specialist me, HoursInput form)
    {
        var week = new JsonObject();
        for (var d = 0; d < 7 && d < form.Days.Length; d++)
        {
            var day = form.Days[d];
            var name = Words.Date(new DateOnly(2026, 1, 4).AddDays(d), "dddd");   // 4 January 2026 is a Sunday
            if (day.On)
            {
                if (!TimeOnly.TryParseExact(day.Start, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) || !TimeOnly.TryParseExact(day.End, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
                    return Result.Bad(name.English + ": enter when you start and finish.", name.Arabic + ": أدخل وقت البداية والنهاية.");
                if (end <= start) return Result.Bad(name.English + ": the end must be after the start.", name.Arabic + ": يجب أن تكون النهاية بعد البداية.");
                if ((end - start).TotalMinutes < form.Minutes) return Result.Bad(name.English + ": the hours are shorter than one session.", name.Arabic + ": الوقت أقصر من جلسة واحدة.");
            }
            week[BookingService.DayKeys[d]] = new JsonObject { ["enabled"] = day.On, ["start"] = day.Start, ["end"] = day.End };
        }
        if (!form.Days.Any(d => d.On)) return Result.Bad("Choose at least one working day.", "اختر يوم عمل واحدًا على الأقل.");
        var saved = await bookings.SaveAvailabilityAsync(me, new JsonObject { ["slotDuration"] = form.Minutes, ["weeklySchedule"] = week });
        return saved.Status == 200 ? new(true, "Saved. Families can book these hours now.", "حُفظت أوقاتك. يمكن للعائلات الحجز فيها الآن.")
            : Result.Bad(saved.Message!, "لم تُحفظ الأوقات. راجع الأيام ومدة الجلسة.");
    }

    // ================= earnings =================

    private const int PageSize = 40;

    /// <param name="filter">all, waiting (not transferred yet) or sent.</param>
    public async Task<EarningsModel> EarningsAsync(Specialist me, string? filter, string? search, bool everything)
    {
        filter = filter is "waiting" or "sent" ? filter : "all";
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var paid = await db.Bookings.AsNoTracking().AsSplitQuery().Where(b => b.SpecialistId == me.SpecialistId && b.Payments.Any(p => p.Status == "paid"))
            .Include(b => b.Child).Include(b => b.Payments).Include(b => b.Report).ToListAsync();
        var rows = paid.Where(b => b.Status == BookingService.Completed).Select(b =>
        {
            var p = b.Payments.First(x => x.Status == "paid");
            return new EarningRow(SpecialistDayService.Card(b), p.Amount, p.Commission, p.SpecialistNet, p.PayoutStatus == "transferred", p.TransferredAt);
        }).OrderByDescending(r => r.Session.Start).ToList();
        var coming = paid.Where(b => b.Status is BookingService.Confirmed or BookingService.Proposed).Select(b => b.Payments.First(x => x.Status == "paid").SpecialistNet).ToList();

        var first = new DateOnly(DateTime.Now.Year, DateTime.Now.Month, 1);
        var months = Enumerable.Range(0, 6).Select(i => first.AddMonths(i - 5)).Select(m =>
        {
            var inside = rows.Where(r => r.Session.Date.Year == m.Year && r.Session.Date.Month == m.Month).ToList();
            return (m, inside.Sum(r => r.Net), inside.Count);
        }).ToArray();

        var list = rows.Where(r => filter == "all" || r.Transferred == (filter == "sent"))
            .Where(r => search == null || r.Session.Child.Contains(search, StringComparison.CurrentCultureIgnoreCase) || r.Session.Id.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
        var more = !everything && list.Count > PageSize;
        return new(filter, search, more ? list.Take(PageSize).ToList() : list, more, rows.Count, rows.Count(r => !r.Transferred), rows.Count(r => r.Transferred),
            rows.Sum(r => r.Net), rows.Where(r => !r.Transferred).Sum(r => r.Net), rows.Where(r => r.Transferred).Sum(r => r.Net), coming.Sum(), coming.Count, months,
            await directory.CommissionRateAsync(), string.IsNullOrEmpty(me.Currency) ? "JOD" : me.Currency, me.PayPalEmail, await payouts.MineAsync(me.SpecialistId));
    }

    // ================= settings =================

    /// <summary>Which subjects the bell shows. Kept with the specialist, so every device has the same choice.</summary>
    public static Dictionary<string, bool> NoticesOf(Specialist me)
    {
        var saved = SpecialistDirectory.ParseObject(me.ProfileJson)[SpecialistDirectory.NoticesField] as JsonObject;
        return Notices.ToDictionary(n => n.Key, n => saved?[n.Key] is JsonValue v && v.TryGetValue<bool>(out var on) ? on : n.On);
    }

    public async Task<Result> SaveNoticesAsync(Specialist me, string[] chosen)
    {
        var profile = SpecialistDirectory.ParseObject(me.ProfileJson);
        profile[SpecialistDirectory.NoticesField] = new JsonObject(Notices.Select(n => KeyValuePair.Create(n.Key, (JsonNode?)chosen.Contains(n.Key))));
        me.ProfileJson = profile.ToJsonString();
        await db.SaveChangesAsync();
        return new(true, "Your choices are saved.", "حُفظت اختياراتك.");
    }

    public async Task<Result> SavePhoneAsync(Specialist me, string? phone)
    {
        phone = (phone ?? "").Trim();
        if (!PhonePattern().IsMatch(phone)) return Result.Bad("Enter a phone number, for example +962 79 000 0000.", "أدخل رقم هاتف، مثل ‎+962 79 000 0000.");
        me.User.PhoneNumber = phone;
        await db.SaveChangesAsync();
        return new(true, "Your phone number is saved.", "حُفظ رقم هاتفك.");
    }
}
