using System.Text.Json;
using System.Text.Json.Nodes;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

// Specialist records shaped the way the pages expect them, plus the private credential files
// (kept in App_Data, outside wwwroot, and served only through FilesController to the specialist and admins).
public class SpecialistDirectory(ApplicationDbContext db, IWebHostEnvironment env)
{
    public static readonly string[] ProofKeys = ["licenseProof", "qualificationProof"];
    public static readonly string[] Statuses = ["pending", "approved", "rejected", "needs_changes", "suspended"];

    /// <summary>The specialist's bell choices inside ProfileJson (SpecialistPracticeService). Never part of the profile others read.</summary>
    public const string NoticesField = "_notices";

    // Fields the browser may never write into the stored profile document.
    public static readonly string[] ServerOwnedFields =
    [
        "id", "email", "registrationUserId", "userId", "status", "verificationStatus", "approvedAt", "rejectedAt",
        "rejectionReason", "reviewHistory", "reviewChecklist", "reviewEvidence", "reviewedBy", "reviewedAt",
        "changesRequestedAt", "changesRequestReason", "suspendedAt", "suspensionReason", "reactivatedAt",
        "credentialProofs", "accountStatus", "createdAt", "_proofs", NoticesField, "rating", "reviews"
    ];

    // Review fields written by administrators (Specialist.ReviewJson).
    public static readonly string[] ReviewFields =
    [
        "reviewHistory", "reviewChecklist", "reviewEvidence", "reviewedBy", "reviewedAt", "rejectedAt", "rejectionReason",
        "changesRequestedAt", "changesRequestReason", "suspendedAt", "suspensionReason", "reactivatedAt"
    ];

    // The pages use the names "Arabic" / "English"; the table stores language codes.
    private static readonly Dictionary<string, string> LanguageNames = new() { ["ar"] = "Arabic", ["en"] = "English" };
    public static string? LanguageCode(string? value) =>
        value == null ? null : LanguageNames.ContainsKey(value) ? value : LanguageNames.FirstOrDefault(p => p.Value == value).Key;
    public static string LanguageName(string code) => LanguageNames.GetValueOrDefault(code, code);

    public IQueryable<Specialist> Query() => db.Specialists
        .Include(s => s.User).Include(s => s.Specialty).Include(s => s.SpecialistLanguages);

    // full = the specialist themself or an administrator; otherwise only the public profile.
    public static JsonObject ToClient(Specialist s, bool full)
    {
        var result = ParseObject(s.ProfileJson);
        var proofs = result["_proofs"] as JsonObject;
        result.Remove("_proofs");
        result.Remove(NoticesField);

        result["id"] = s.ClientId;
        result["registrationUserId"] = s.UserId;
        result["fullName"] = s.User.FullName;
        result["email"] = s.User.Email;
        result["specialtyKey"] = s.Specialty.SpecialtyKey;
        result["specialty"] = s.Specialty.NameEn;
        result["specialtyAr"] = s.Specialty.NameAr;
        result["experience"] = s.ExperienceYears;
        result["qualification"] = s.Qualification;
        result["licenseNumber"] = s.LicenseNumber;
        result["bio"] = s.Bio;
        result["price"] = s.SessionFee;
        result["currency"] = s.Currency;
        var types = new JsonArray();
        if (s.OffersOnline) types.Add("online");
        if (s.OffersInPerson) types.Add("in-person");
        result["consultationTypes"] = types;
        result["consultationLabel"] = s.OffersOnline && s.OffersInPerson ? "Online & In-person" : s.OffersOnline ? "Online" : "In-person";
        result["languages"] = new JsonArray(s.SpecialistLanguages.Select(l => (JsonNode)LanguageName(l.Language)).ToArray());
        result["status"] = s.VerificationStatus;
        result["verificationStatus"] = s.VerificationStatus == "suspended" ? "approved" : s.VerificationStatus;
        result["approvedAt"] = s.ApprovedAt?.ToString("o");
        result["createdAt"] = s.CreatedAt.ToString("o");
        result["accountStatus"] = s.User.Status;
        // Ratings come from session reviews (day 5); until then none.
        result["rating"] = null;
        result["reviews"] = 0;

        if (full)
        {
            result["phone"] = s.User.PhoneNumber;
            foreach (var (key, value) in ParseObject(s.ReviewJson))
                result[key] = value?.DeepClone();
            var files = new JsonObject();
            if (proofs != null)
                foreach (var (key, value) in proofs)
                    if (value is JsonObject meta)
                        files[key] = new JsonObject
                        {
                            ["name"] = meta["name"]?.DeepClone(),
                            ["type"] = meta["type"]?.DeepClone(),
                            ["size"] = meta["size"]?.DeepClone(),
                            ["data"] = $"/files/credential/{Uri.EscapeDataString(s.ClientId)}/{key}"
                        };
            result["credentialProofs"] = files;
            result["credentialFileName"] = s.CredentialFileName;
        }
        else
        {
            foreach (var key in new[] { "phone", "notificationEmail", "credentialProofs" }) result.Remove(key);
        }
        return result;
    }

    public static JsonObject ParseObject(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new JsonObject();
        try { return JsonNode.Parse(json) as JsonObject ?? new JsonObject(); }
        catch (JsonException) { return new JsonObject(); }
    }

    // ---- private credential files ----

    private string Folder(int specialistId) => Path.Combine(env.ContentRootPath, "App_Data", "credentials", specialistId.ToString());

    public string? ProofPath(Specialist s, string key)
    {
        if (!ProofKeys.Contains(key)) return null;
        var meta = ParseObject(s.ProfileJson)["_proofs"]?[key];
        var file = meta?["file"]?.GetValue<string>();
        if (string.IsNullOrEmpty(file) || file.Contains("..") || file.Contains('/') || file.Contains('\\')) return null;
        var path = Path.Combine(Folder(s.SpecialistId), file);
        return File.Exists(path) ? path : null;
    }

    // Saves a "data:" URL sent by the sign-up page. Returns the stored metadata, or an error message.
    public async Task<(JsonObject? Meta, string? Error)> SaveProofAsync(Specialist s, string key, JsonObject doc)
    {
        var data = doc["data"]?.GetValue<string>() ?? "";
        var type = doc["type"]?.GetValue<string>() ?? "";
        var ext = type switch { "application/pdf" => ".pdf", "image/jpeg" => ".jpg", "image/png" => ".png", _ => null };
        var comma = data.IndexOf(',');
        if (ext == null || !data.StartsWith("data:" + type + ";base64,") || comma < 0)
            return (null, "Choose a PDF, JPG or PNG file up to 1 MB.");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(data[(comma + 1)..]); }
        catch (FormatException) { return (null, "The document could not be read."); }
        if (bytes.Length == 0 || bytes.Length > 1024 * 1024) return (null, "Choose a PDF, JPG or PNG file up to 1 MB.");
        // Check the file really is what it claims to be.
        var ok = ext switch
        {
            ".pdf" => bytes.Length > 4 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46,
            ".png" => bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
            _ => bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF
        };
        if (!ok) return (null, "The document type does not match its contents.");

        Directory.CreateDirectory(Folder(s.SpecialistId));
        foreach (var old in Directory.GetFiles(Folder(s.SpecialistId), key + ".*")) File.Delete(old);
        var file = key + ext;
        await File.WriteAllBytesAsync(Path.Combine(Folder(s.SpecialistId), file), bytes);
        var name = doc["name"]?.GetValue<string>() ?? file;
        if (name.Length > 200) name = name[..200];
        return (new JsonObject { ["name"] = name, ["type"] = type, ["size"] = bytes.Length, ["file"] = file }, null);
    }

    // ---- platform settings ----

    public async Task<string?> SettingAsync(string key) =>
        (await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.SettingKey == key))?.Value;

    public async Task<decimal> CommissionRateAsync() =>
        decimal.TryParse(await SettingAsync("commissionRate"), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var rate) ? rate : 10m;
}
