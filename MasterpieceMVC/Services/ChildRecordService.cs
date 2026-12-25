using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// What the family records about a child: health notes, growth, vaccinations, observations (including activity
// results), milestone ticks, follow-ups on specialist reports, and the photo album.
// Only people who may open the child (FamilyService.AccessibleChildren) read or change these records.
public partial class ChildRecordService(ApplicationDbContext db, IWebHostEnvironment env)
{
    // Page key prefix → record kind. Each key holds the list for one child: <prefix><child id>.
    public static readonly Dictionary<string, string> ListPrefixes = new()
    {
        ["rafiqHealthNotes_"] = "note",
        ["rafiqGrowth_"] = "growth",
        ["rafiqVaccinations_"] = "vaccine",
        ["rafiqAgeObservations_"] = "observation"
    };
    public const string MilestonePrefix = "rafiqMilestoneChecks_";
    public const string FollowUpPrefix = "rafiqReportFollowup_";
    public const string AlbumPrefix = "rafiqAlbum_";
    public static readonly string[] Prefixes = [.. ListPrefixes.Keys, MilestonePrefix, FollowUpPrefix, AlbumPrefix];

    private static readonly string[] NoteCategories = ["checkup", "symptom", "medication", "other"];
    private static readonly string[] MilestoneStatuses = ["yes", "not_yet"];
    private static readonly string[] FollowUpStatuses = ["planned", "tried", "question"];
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private const int MaxRecordJson = 20_000;

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex ClientIdPattern();
    [GeneratedRegex("^[a-z][a-z-]{0,49}$")]
    private static partial Regex TypePattern();

    public record Result(int Status, string? Message)
    {
        public static readonly Result Ok = new(200, null);
        public static Result Bad(string m) => new(400, m);
        public static readonly Result Forbidden = new(403, "Not allowed.");
    }

    private static string? Str(JsonObject? o, string key) =>
        o?[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static decimal? Num(JsonObject o, string key)
    {
        if (o[key] is not JsonValue v) return null;
        if (v.TryGetValue<decimal>(out var d)) return d;
        return v.TryGetValue<string>(out var s) && decimal.TryParse(s, NumberStyles.Number, Inv, out d) ? d : null;
    }

    private static bool TryDate(string? text, out DateOnly date) =>
        DateOnly.TryParseExact(text ?? "", "yyyy-MM-dd", Inv, DateTimeStyles.None, out date);

    private static string? CheckDate(Child child, string? text, out DateOnly date)
    {
        if (!TryDate(text, out date) || date > DateOnly.FromDateTime(DateTime.Now)) return "Choose a valid date that is not in the future.";
        if (date < child.DateOfBirth) return "The record date must be on or after your child’s birth date.";
        return null;
    }

    // ================= reading =================

    // Everything above for the given children (all of them accessible to the viewer).
    public async Task FillAsync(Dictionary<string, string?> data, IReadOnlyCollection<Child> children)
    {
        var ids = children.Select(c => c.ChildId).ToList();
        var byId = children.ToDictionary(c => c.ChildId);

        var notes = await db.HealthNotes.AsNoTracking().Where(x => ids.Contains(x.ChildId)).ToListAsync();
        var growth = await db.GrowthMeasurements.AsNoTracking().Where(x => ids.Contains(x.ChildId)).ToListAsync();
        var vaccines = await db.ChildVaccinations.Include(x => x.Vaccine).AsNoTracking().Where(x => ids.Contains(x.ChildId)).ToListAsync();
        var answers = await NoteAdviceService.ForChildrenAsync(db, ids);
        var observations = await db.Observations.AsNoTracking().Where(x => ids.Contains(x.ChildId)).OrderBy(x => x.CreatedAt).ToListAsync();
        var checks = await db.ChildMilestones.Include(x => x.Milestone).AsNoTracking().Where(x => ids.Contains(x.ChildId)).ToListAsync();
        var photos = await db.AlbumPhotos.AsNoTracking().Where(x => ids.Contains(x.ChildId)).OrderBy(x => x.CreatedAt).ToListAsync();
        var followUps = await db.ReportFollowUps.Include(f => f.Report).ThenInclude(r => r.Booking)
            .Include(f => f.Report).ThenInclude(r => r.ReportRecommendations)
            .Include(f => f.FollowUpResponses)
            .AsNoTracking().Where(f => ids.Contains(f.Report.Booking.ChildId)).ToListAsync();

        foreach (var c in children)
        {
            data["rafiqHealthNotes_" + c.ClientId] = List(notes.Where(x => x.ChildId == c.ChildId).Select(x =>
                Record(x.DataJson, x.ClientId, c, x.NoteDate, x.UpdatedAt, x.DeletedAt, r =>
                {
                    r["title"] = x.Title; r["category"] = x.Category; r["details"] = x.Details;
                })));
            data["rafiqGrowth_" + c.ClientId] = List(growth.Where(x => x.ChildId == c.ChildId).Select(x =>
                Record(x.DataJson, x.ClientId, c, x.MeasuredOn, x.UpdatedAt, x.DeletedAt, r =>
                {
                    r["height"] = x.HeightCm; r["weight"] = x.WeightKg;
                })));
            data["rafiqVaccinations_" + c.ClientId] = List(vaccines.Where(x => x.ChildId == c.ChildId).Select(x =>
                Record(x.DataJson, x.ClientId, c, x.DateGiven, x.UpdatedAt, x.DeletedAt, r =>
                {
                    r["name"] = x.VaccineName; r["provider"] = x.Provider ?? ""; r["note"] = x.Note ?? "";
                    if (x.Vaccine != null) r["scheduleKey"] = x.Vaccine.ScheduleKey;
                })));
            data["rafiqAgeObservations_" + c.ClientId] = List(observations.Where(x => x.ChildId == c.ChildId).Select(x =>
                Record(x.DataJson, x.ClientId, c, null, x.UpdatedAt, x.DeletedAt, r =>
                {
                    r["type"] = x.ObservationType; r["text"] = x.Text; r["createdAt"] = Stamp(x.CreatedAt);
                    if (answers.TryGetValue(x.ObservationId, out var answer)) r["rafiqReply"] = answer;
                })));

            var ticks = new JsonObject();
            foreach (var t in checks.Where(x => x.ChildId == c.ChildId)) ticks[t.Milestone.MilestoneKey] = t.Status;
            data[MilestonePrefix + c.ClientId] = ticks.ToJsonString();

            data[AlbumPrefix + c.ClientId] = List(photos.Where(x => x.ChildId == c.ChildId).Select(p => (JsonNode)new JsonObject
            {
                ["id"] = p.ClientId, ["childId"] = c.ClientId, ["url"] = "/files/album/" + p.ClientId,
                ["filename"] = p.FileName, ["title"] = p.Title, ["date"] = p.TakenOn?.ToString("yyyy-MM-dd", Inv),
                ["description"] = p.Caption ?? "", ["size"] = p.SizeBytes, ["type"] = p.ContentType,
                ["createdAt"] = Stamp(p.CreatedAt), ["createdBy"] = p.UploadedByUserId, ["createdByName"] = p.UploadedByName
            }));
        }

        foreach (var f in followUps)
        {
            var child = byId[f.Report.Booking.ChildId];
            var recs = f.Report.ReportRecommendations.OrderBy(r => r.OrderNo).ToList();
            data[FollowUpPrefix + child.ClientId + "_" + f.Report.Booking.ClientId] = new JsonObject
            {
                ["childId"] = child.ClientId,
                ["bookingId"] = f.Report.Booking.ClientId,
                ["reportId"] = ReportService.ReportClientId(f.Report.Booking),
                ["responses"] = new JsonArray(f.FollowUpResponses.Select(x => (JsonNode)new JsonObject
                {
                    ["index"] = recs.FindIndex(r => r.RecommendationId == x.RecommendationId),
                    ["recommendation"] = recs.FirstOrDefault(r => r.RecommendationId == x.RecommendationId)?.Text,
                    ["status"] = x.Status
                }).ToArray()),
                ["note"] = f.Note ?? "",
                ["reminderDate"] = f.ReminderDate?.ToString("yyyy-MM-dd", Inv) ?? "",
                ["updatedAt"] = Stamp(f.UpdatedAt)
            }.ToJsonString();
        }
    }

    private static string List(IEnumerable<JsonNode> items) => new JsonArray(items.ToArray()).ToJsonString();

    // Times are saved in UTC. The Z says so to the browser, which shows them in local time.
    private static string Stamp(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc).ToString("o");

    // The stored page record, with the server's own values on top.
    private static JsonNode Record(string? dataJson, string clientId, Child child, DateOnly? date, DateTime updatedAt, DateTime? deletedAt,
        Action<JsonObject> columns)
    {
        var r = SpecialistDirectory.ParseObject(dataJson);
        r["id"] = clientId;
        r["childId"] = child.ClientId;
        if (date != null) r["date"] = date.Value.ToString("yyyy-MM-dd", Inv);
        r["updatedAt"] = Stamp(updatedAt);
        if (deletedAt != null) r["_deletedAt"] = Stamp(deletedAt.Value); else r.Remove("_deletedAt");
        columns(r);
        return r;
    }

    // ================= saving a record of a list =================

    public async Task<Result> SaveRecordAsync(ApplicationUser me, Child child, string kind, JsonObject input)
    {
        var id = Str(input, "id");
        if (id == null || !ClientIdPattern().IsMatch(id)) return Result.Bad("Invalid record id.");
        var sentChild = Str(input, "childId");
        if (sentChild != null && sentChild != child.ClientId) return Result.Bad("This record belongs to another child.");
        if (input.ToJsonString().Length > MaxRecordJson) return Result.Bad("This record is too long.");
        DateTime? deleted = input["_deletedAt"] != null ? DateTime.UtcNow : null;

        // Who added it is decided here, not by the page.
        var stored = (JsonObject)input.DeepClone();
        foreach (var key in new[] { "id", "childId", "_deletedAt", "updatedAt", "rafiqReply" }) stored.Remove(key);
        stored["updatedBy"] = me.Id;
        stored["updatedByName"] = me.FullName;

        switch (kind)
        {
            case "note":
            {
                var error = CheckDate(child, Str(input, "date"), out var date);
                var title = Str(input, "title")?.Trim() ?? "";
                var details = Str(input, "details")?.Trim() ?? "";
                var category = Str(input, "category");
                error ??= title.Length is 0 or > 200 ? "Give this note a short title (up to 200 characters)." :
                    details.Length is 0 or > 4000 ? "Write what you want to remember (up to 4000 characters)." :
                    !NoteCategories.Contains(category) ? "Choose a category." : null;
                if (error != null) return Result.Bad(error);
                var row = await db.HealthNotes.FirstOrDefaultAsync(x => x.ClientId == id);
                if (row != null && row.ChildId != child.ChildId) return Result.Forbidden;
                if (row == null) db.HealthNotes.Add(row = new HealthNote { ClientId = id, ChildId = child.ChildId });
                Owner(stored, row.DataJson, me);
                row.NoteDate = date; row.Title = title; row.Details = details; row.Category = category!;
                row.DataJson = stored.ToJsonString(); row.UpdatedAt = DateTime.UtcNow; row.DeletedAt = deleted;
                break;
            }
            case "growth":
            {
                var error = CheckDate(child, Str(input, "date"), out var date);
                var height = Num(input, "height");
                var weight = Num(input, "weight");
                error ??= height == null && weight == null ? "Enter at least one measurement." :
                    height is <= 0 or > 250 ? "Enter a height between 0 and 250 centimeters." :
                    weight is <= 0 or > 200 ? "Enter a weight between 0 and 200 kilograms." : null;
                if (error != null) return Result.Bad(error);
                var row = await db.GrowthMeasurements.FirstOrDefaultAsync(x => x.ClientId == id);
                if (row != null && row.ChildId != child.ChildId) return Result.Forbidden;
                if (row == null) db.GrowthMeasurements.Add(row = new GrowthMeasurement { ClientId = id, ChildId = child.ChildId });
                Owner(stored, row.DataJson, me);
                row.MeasuredOn = date; row.HeightCm = height; row.WeightKg = weight;
                row.DataJson = stored.ToJsonString(); row.UpdatedAt = DateTime.UtcNow; row.DeletedAt = deleted;
                break;
            }
            case "vaccine":
            {
                var error = CheckDate(child, Str(input, "date"), out var date);
                var name = Str(input, "name")?.Trim() ?? "";
                var provider = Str(input, "provider")?.Trim() ?? "";
                var note = Str(input, "note")?.Trim() ?? "";
                error ??= name.Length is 0 or > 200 ? "Enter the vaccine name as shown on the vaccination record." :
                    provider.Length > 200 ? "The place name is too long." : note.Length > 500 ? "The note is too long." : null;
                if (error != null) return Result.Bad(error);
                var key = Str(input, "scheduleKey");
                var vaccine = key == null ? null : await db.Vaccines.FirstOrDefaultAsync(v => v.ScheduleKey == key);
                var row = await db.ChildVaccinations.FirstOrDefaultAsync(x => x.ClientId == id);
                if (row != null && row.ChildId != child.ChildId) return Result.Forbidden;
                if (row == null) db.ChildVaccinations.Add(row = new ChildVaccination { ClientId = id, ChildId = child.ChildId });
                Owner(stored, row.DataJson, me);
                row.DateGiven = date; row.VaccineName = name; row.Provider = provider; row.Note = note; row.VaccineId = vaccine?.VaccineId;
                row.DataJson = stored.ToJsonString(); row.UpdatedAt = DateTime.UtcNow; row.DeletedAt = deleted;
                break;
            }
            case "observation":
            {
                var type = Str(input, "type") ?? "observation";
                var text = Str(input, "text")?.Trim() ?? "";
                if (!TypePattern().IsMatch(type)) return Result.Bad("Unknown observation type.");
                if (text.Length is 0 or > 4000) return Result.Bad("Write the observation (up to 4000 characters).");
                if (input["followUps"] is JsonArray follow && (follow.Count > 50 || follow.Any(f => (Str(f as JsonObject, "text") ?? "").Length > 2000)))
                    return Result.Bad("A follow-up is too long.");
                var row = await db.Observations.FirstOrDefaultAsync(x => x.ClientId == id);
                if (row != null && row.ChildId != child.ChildId) return Result.Forbidden;
                if (row == null)
                {
                    db.Observations.Add(row = new Observation { ClientId = id, ChildId = child.ChildId, CreatedAt = DateTime.UtcNow });
                    if (DateTime.TryParse(Str(input, "createdAt"), Inv, DateTimeStyles.RoundtripKind, out var at) && at <= DateTime.UtcNow.AddMinutes(5))
                        row.CreatedAt = at.ToUniversalTime();
                }
                Owner(stored, row.DataJson, me);
                row.ObservationType = type; row.Text = text;
                row.DataJson = stored.ToJsonString(); row.UpdatedAt = DateTime.UtcNow; row.DeletedAt = deleted;
                if (type == "daily-moment") await SaveActivityResultAsync(child, id, input, deleted != null);
                break;
            }
            default:
                return Result.Bad("Unknown record type.");
        }
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    // The first person to add a record stays its author.
    private static void Owner(JsonObject stored, string? previous, ApplicationUser me)
    {
        var old = SpecialistDirectory.ParseObject(previous);
        stored["createdBy"] = old["createdBy"]?.DeepClone() ?? me.Id;
        stored["createdByName"] = old["createdByName"]?.DeepClone() ?? me.FullName;
    }

    // An activity result is also kept as a ChildActivity row (which idea, which day, how it went).
    private async Task SaveActivityResultAsync(Child child, string clientId, JsonObject input, bool deleted)
    {
        var row = await db.ChildActivities.FirstOrDefaultAsync(x => x.ClientId == clientId);
        var activity = await db.Activities.FirstOrDefaultAsync(a => a.ActivityKey == Str(input, "activityId"));
        if (deleted || activity == null || !TryDate(Str(input, "day"), out var day))
        {
            if (row != null) db.ChildActivities.Remove(row);
            return;
        }
        if (row == null) db.ChildActivities.Add(row = new ChildActivity { ClientId = clientId, ChildId = child.ChildId });
        row.ActivityId = activity.ActivityId;
        row.ActivityDate = day;
        row.Outcome = (Str(input, "outcome") ?? "").Length is > 0 and <= 30 ? Str(input, "outcome")! : "noted";
        var note = Str(input, "note")?.Trim();
        row.Note = string.IsNullOrEmpty(note) ? null : note.Length > 500 ? note[..500] : note;
    }

    // ================= milestone ticks =================

    public async Task<Result> SaveMilestonesAsync(Child child, JsonObject input)
    {
        if (input.Count > 500) return Result.Bad("Too many milestones.");
        var wanted = new Dictionary<string, string>();
        foreach (var (key, value) in input)
        {
            var status = value is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
            if (status == null || !MilestoneStatuses.Contains(status)) return Result.Bad("Choose “seen it” or “not yet”.");
            wanted[key] = status;
        }
        var milestones = await db.Milestones.Where(m => wanted.Keys.Contains(m.MilestoneKey)).ToDictionaryAsync(m => m.MilestoneKey);
        var rows = await db.ChildMilestones.Include(x => x.Milestone).Where(x => x.ChildId == child.ChildId).ToListAsync();
        db.ChildMilestones.RemoveRange(rows.Where(r => !wanted.ContainsKey(r.Milestone.MilestoneKey)));
        foreach (var (key, status) in wanted)
        {
            if (!milestones.TryGetValue(key, out var milestone)) continue;   // not a CDC checkpoint we know
            var row = rows.FirstOrDefault(r => r.MilestoneId == milestone.MilestoneId);
            if (row == null) db.ChildMilestones.Add(new ChildMilestone { ChildId = child.ChildId, MilestoneId = milestone.MilestoneId, Status = status, CheckedAt = DateTime.UtcNow });
            else if (row.Status != status) { row.Status = status; row.CheckedAt = DateTime.UtcNow; }
        }
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    // ================= follow-up on a specialist report =================

    public async Task<Result> SaveFollowUpAsync(Child child, JsonObject input)
    {
        var report = await db.Reports.Include(r => r.Booking).Include(r => r.ReportRecommendations)
            .FirstOrDefaultAsync(r => r.Booking.ClientId == Str(input, "bookingId") && r.Booking.ChildId == child.ChildId && r.Status == "submitted");
        if (report == null) return Result.Bad("The report for this visit was not found.");
        var note = Str(input, "note")?.Trim() ?? "";
        if (note.Length > 2000) return Result.Bad("Keep the note under 2000 characters.");
        DateOnly? reminder = null;
        var reminderText = Str(input, "reminderDate");
        if (!string.IsNullOrEmpty(reminderText))
        {
            if (!TryDate(reminderText, out var d)) return Result.Bad("Choose a valid reminder date.");
            reminder = d;
        }
        var recs = report.ReportRecommendations.OrderBy(r => r.OrderNo).ToList();
        var responses = new List<(int Index, string Status)>();
        foreach (var item in (input["responses"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (item["index"] is not JsonValue iv || !iv.TryGetValue<int>(out var index) || index < 0 || index >= recs.Count)
                return Result.Bad("This recommendation is not in the report.");
            var status = Str(item, "status");
            if (status == null || !FollowUpStatuses.Contains(status)) return Result.Bad("Choose a status for each recommendation.");
            responses.Add((index, status));
        }

        var row = await db.ReportFollowUps.Include(f => f.FollowUpResponses).FirstOrDefaultAsync(f => f.ReportId == report.ReportId);
        if (row == null) db.ReportFollowUps.Add(row = new ReportFollowUp { ReportId = report.ReportId });
        row.Note = note.Length == 0 ? null : note;
        row.ReminderDate = reminder;
        row.UpdatedAt = DateTime.UtcNow;
        db.FollowUpResponses.RemoveRange(row.FollowUpResponses);
        foreach (var (index, status) in responses.DistinctBy(r => r.Index))
            row.FollowUpResponses.Add(new FollowUpResponse { RecommendationId = recs[index].RecommendationId, Status = status });
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    // ================= album =================

    public static readonly Dictionary<string, string> PhotoTypes = new()
    {
        ["image/jpeg"] = ".jpg", ["image/png"] = ".png", ["image/webp"] = ".webp", ["image/gif"] = ".gif"
    };
    public const long MaxPhotoBytes = 15 * 1024 * 1024;

    private string AlbumFolder(int childId) => Path.Combine(env.ContentRootPath, "App_Data", "album", childId.ToString(Inv));

    public string? PhotoPath(AlbumPhoto p)
    {
        var path = Path.Combine(AlbumFolder(p.ChildId), p.ImageUrl);
        return p.ImageUrl.Contains("..") || p.ImageUrl.Contains('/') || p.ImageUrl.Contains('\\') || !File.Exists(path) ? null : path;
    }

    private static bool LooksLike(byte[] b, string type) => type switch
    {
        "image/jpeg" => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF,
        "image/png" => b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47,
        "image/gif" => b.Length > 6 && b[0] == 0x47 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x38,
        "image/webp" => b.Length > 12 && b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46 && b[8] == 0x57 && b[9] == 0x45 && b[10] == 0x42 && b[11] == 0x50,
        _ => false
    };

    public async Task<(JsonObject? Photo, Result Result)> UploadPhotoAsync(ApplicationUser me, Child child, IFormFile? file, string? date, string? description)
    {
        if (file == null || file.Length == 0 || file.Length > MaxPhotoBytes) return (null, Result.Bad("The photo must be between 1 byte and 15 MB."));
        if (!PhotoTypes.TryGetValue(file.ContentType, out var ext)) return (null, Result.Bad("Use JPEG, PNG, WebP or GIF."));
        if (await db.AlbumPhotos.CountAsync(p => p.ChildId == child.ChildId) >= 500) return (null, Result.Bad("This album is full (500 photos)."));
        var error = CheckDate(child, date, out var taken);
        if (error != null) return (null, Result.Bad(error));
        description = description?.Trim() ?? "";
        if (description.Length > 500) return (null, Result.Bad("Keep the description under 500 characters."));

        using var memory = new MemoryStream();
        await file.CopyToAsync(memory);
        var bytes = memory.ToArray();
        if (!LooksLike(bytes, file.ContentType)) return (null, Result.Bad(file.FileName + ": this image could not be opened."));

        var clientId = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(AlbumFolder(child.ChildId));
        await File.WriteAllBytesAsync(Path.Combine(AlbumFolder(child.ChildId), clientId + ext), bytes);
        var name = Path.GetFileName(file.FileName);
        if (name.Length > 260) name = name[..260];
        var title = Path.GetFileNameWithoutExtension(name);
        title = string.IsNullOrWhiteSpace(title) ? "A little memory" : title.Length > 120 ? title[..120] : title;
        var photo = new AlbumPhoto
        {
            ClientId = clientId, ChildId = child.ChildId, ImageUrl = clientId + ext, FileName = name, Title = title,
            Caption = description.Length == 0 ? null : description, TakenOn = taken, ContentType = file.ContentType,
            SizeBytes = bytes.Length, UploadedByUserId = me.Id, UploadedByName = me.FullName, CreatedAt = DateTime.UtcNow
        };
        db.AlbumPhotos.Add(photo);
        await db.SaveChangesAsync();
        return (new JsonObject
        {
            ["id"] = clientId, ["childId"] = child.ClientId, ["url"] = "/files/album/" + clientId, ["filename"] = name, ["title"] = title,
            ["date"] = taken.ToString("yyyy-MM-dd", Inv), ["description"] = description, ["size"] = bytes.Length, ["type"] = file.ContentType,
            ["createdAt"] = Stamp(photo.CreatedAt), ["createdBy"] = me.Id, ["createdByName"] = me.FullName
        }, Result.Ok);
    }

    public async Task<Result> UpdatePhotoAsync(AlbumPhoto photo, Child child, string? title, string? date, string? description)
    {
        title = title?.Trim() ?? "";
        if (title.Length is 0 or > 200) return Result.Bad("Enter a title (up to 200 characters).");
        var error = CheckDate(child, date, out var taken);
        if (error != null) return Result.Bad(error);
        description = description?.Trim() ?? "";
        if (description.Length > 500) return Result.Bad("Keep the description under 500 characters.");
        photo.Title = title; photo.TakenOn = taken; photo.Caption = description.Length == 0 ? null : description;
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    public async Task DeletePhotoAsync(AlbumPhoto photo)
    {
        var path = PhotoPath(photo);
        db.AlbumPhotos.Remove(photo);
        await db.SaveChangesAsync();
        if (path != null) File.Delete(path);
    }
}
