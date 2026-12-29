using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data;

// Runs once at start-up. Every step checks first, so running it again never duplicates data.
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        await db.Database.MigrateAsync();

        await SeedRolesAsync(roleManager);
        await SeedLookupsAsync(db);
        await SeedLibrariesAsync(db, scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>().ContentRootPath);
        await SeedAccountsAsync(db, userManager, config, logger, scope.ServiceProvider);
    }

    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var role in AppRoles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
    }

    private static async Task SeedLookupsAsync(ApplicationDbContext db)
    {
        // The specialties offered on the specialist sign-up page (key = the value the page sends).
        (string Key, string En, string Ar)[] specialties =
        [
            ("pediatrician", "Pediatrician", "طبيب أطفال"),
            ("psychology", "Child Psychologist", "أخصائي نفسي للأطفال"),
            ("speech", "Speech & Language Specialist", "أخصائي نطق ولغة"),
            ("behavior", "Behavioral Specialist", "أخصائي سلوك"),
            ("occupational", "Occupational Therapist", "أخصائي علاج وظيفي"),
            ("learning", "Learning Difficulties Specialist", "أخصائي صعوبات تعلم"),
            ("development", "Child Development Specialist", "أخصائي نمو الطفل"),
            ("nutrition", "Nutrition Specialist", "أخصائي تغذية"),
            ("family", "Family Counselor", "مرشد أسري")
        ];
        var existing = await db.Specialties.ToDictionaryAsync(s => s.SpecialtyKey);
        foreach (var (key, en, ar) in specialties)
        {
            if (existing.TryGetValue(key, out var row)) { row.NameEn = en; row.NameAr = ar; }
            else db.Specialties.Add(new Specialty { SpecialtyKey = key, NameEn = en, NameAr = ar });
        }

        if (!await db.SupportAreas.AnyAsync())
        {
            db.SupportAreas.AddRange(
                new SupportArea { AreaKey = "speech", NameEn = "Speech and language", NameAr = "النطق واللغة" },
                new SupportArea { AreaKey = "motor", NameEn = "Movement and motor skills", NameAr = "الحركة والمهارات الحركية" },
                new SupportArea { AreaKey = "social", NameEn = "Social communication", NameAr = "التواصل الاجتماعي" },
                new SupportArea { AreaKey = "sensory", NameEn = "Sensory processing", NameAr = "المعالجة الحسية" },
                new SupportArea { AreaKey = "feeding", NameEn = "Feeding and eating", NameAr = "التغذية والأكل" },
                new SupportArea { AreaKey = "sleep", NameEn = "Sleep", NameAr = "النوم" },
                new SupportArea { AreaKey = "behavior", NameEn = "Behavior and emotions", NameAr = "السلوك والمشاعر" },
                new SupportArea { AreaKey = "learning", NameEn = "Learning and attention", NameAr = "التعلم والانتباه" });
        }

        // Matches shared/membership.js: Free = 1 child / 3 AI messages a day, Plus = 20 US dollars, 5 children / 30.
        if (!await db.Plans.AnyAsync())
        {
            db.Plans.AddRange(
                new Plan { Name = "Free", MonthlyPrice = 0m, MaxChildren = 1, DailyActivities = 3 },
                new Plan { Name = "Plus", MonthlyPrice = 20m, MaxChildren = 5, DailyActivities = 30 });
        }
        // The first price was 5. Families that already paid keep their month.
        else await db.Plans.Where(p => p.Name == "Plus" && p.MonthlyPrice == 5m).ExecuteUpdateAsync(s => s.SetProperty(p => p.MonthlyPrice, 20m));

        await db.SaveChangesAsync();
    }

    // CDC milestones, the Jordan vaccination schedule and the home activity library. The lists come from the
    // same page scripts the families see (Data/SeedData/*.json was generated from milestones-cdc.js,
    // jordan-vaccines.js and daily-moments.js), so the keys the pages save always exist here.
    private static async Task SeedLibrariesAsync(ApplicationDbContext db, string root)
    {
        static List<System.Text.Json.JsonElement> Read(string root, string name) =>
            System.Text.Json.JsonSerializer.Deserialize<List<System.Text.Json.JsonElement>>(
                File.ReadAllText(Path.Combine(root, "Data", "SeedData", name))) ?? [];
        static string Str(System.Text.Json.JsonElement e, string key) => e.GetProperty(key).GetString() ?? "";
        static string? Maybe(System.Text.Json.JsonElement e, string key) => e.TryGetProperty(key, out var v) ? v.GetString() : null;
        static int Int(System.Text.Json.JsonElement e, string key) => e.GetProperty(key).GetInt32();

        var milestones = await db.Milestones.ToDictionaryAsync(m => m.MilestoneKey);
        foreach (var m in Read(root, "milestones.json"))
        {
            if (!milestones.TryGetValue(Str(m, "key"), out var row)) db.Milestones.Add(row = new Milestone { MilestoneKey = Str(m, "key") });
            // They belong to the administrator after the first start (Content page).
            if (row.MilestoneId != 0) continue;
            row.AgeMonths = Int(m, "age"); row.Area = Str(m, "area");
            row.TextEn = Str(m, "en"); row.TextAr = Str(m, "ar");
        }
        var vaccines = await db.Vaccines.ToDictionaryAsync(v => v.ScheduleKey);
        foreach (var v in Read(root, "vaccines.json"))
        {
            if (!vaccines.TryGetValue(Str(v, "key"), out var row)) db.Vaccines.Add(row = new Vaccine { ScheduleKey = Str(v, "key") });
            if (row.NoteEn == null)
            {
                (row.NoteEn, row.NoteAr) = (Maybe(v, "noteEn") ?? "", Maybe(v, "noteAr") ?? "");
                row.BornFrom = Maybe(v, "from") is { } day ? DateOnly.Parse(day) : null;
            }
            if (row.VaccineId != 0) continue;
            row.NameEn = Str(v, "en"); row.NameAr = Str(v, "ar"); row.DueAgeMonths = Int(v, "months"); row.DoseNumber = Int(v, "dose");
        }
        var activities = await db.Activities.ToDictionaryAsync(a => a.ActivityKey);
        foreach (var a in Read(root, "activities.json"))
        {
            if (!activities.TryGetValue(Str(a, "key"), out var row)) db.Activities.Add(row = new Activity { ActivityKey = Str(a, "key") });
            if (row.HowEn == null) (row.HowEn, row.HowAr, row.Skill) = (Str(a, "howEn"), Str(a, "howAr"), Str(a, "skill"));
            if (row.ActivityId != 0) continue;
            row.TitleEn = Str(a, "en"); row.TitleAr = Str(a, "ar"); row.MinAgeMonths = Int(a, "min"); row.MaxAgeMonths = Int(a, "max");
        }
        await db.SaveChangesAsync();
    }

    // Accounts and passwords come from configuration ("Seed" section), never from code.
    private static async Task SeedAccountsAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager,
        IConfiguration config, ILogger logger, IServiceProvider services)
    {
        var admin = await EnsureUserAsync(userManager, config.GetSection("Seed:Admin"), AppRoles.Admin, logger);

        var parent = await EnsureUserAsync(userManager, config.GetSection("Seed:Parent"), AppRoles.Parent, logger);
        if (parent != null && !await db.Families.AnyAsync(f => f.UserId == parent.Id))
        {
            var family = new Family { Name = parent.FullName + " family", UserId = parent.Id };
            db.Families.Add(family);
            db.FamilyMembers.Add(new FamilyMember { Family = family, UserId = parent.Id, Relationship = "parent", MemberRole = "owner" });
            await db.SaveChangesAsync();
        }

        var specialistUser = await EnsureUserAsync(userManager, config.GetSection("Seed:Specialist"), AppRoles.Specialist, logger);
        if (specialistUser != null && !await db.Specialists.AnyAsync(s => s.UserId == specialistUser.Id))
        {
            var speech = await db.Specialties.FirstAsync(s => s.SpecialtyKey == "speech");
            var specialist = new Specialist
            {
                UserId = specialistUser.Id,
                ClientId = "specialist_seed",
                SpecialtyId = speech.SpecialtyId,
                Bio = "Speech and language therapist working with young children and their families.",
                ExperienceYears = 8,
                Qualification = "MSc Speech-Language Pathology",
                LicenseNumber = "DEMO-0001",
                SessionFee = 25m,
                Currency = "JOD",
                OffersOnline = true,
                OffersInPerson = true,
                VerificationStatus = "approved",
                ApprovedAt = DateTime.UtcNow
            };
            db.Specialists.Add(specialist);
            await db.SaveChangesAsync();

            db.SpecialistLanguages.AddRange(
                new SpecialistLanguage { SpecialistId = specialist.SpecialistId, Language = "ar" },
                new SpecialistLanguage { SpecialistId = specialist.SpecialistId, Language = "en" });
            var areas = await db.SupportAreas.Where(a => a.AreaKey == "speech" || a.AreaKey == "social").ToListAsync();
            db.SpecialistSupportAreas.AddRange(areas.Select(a =>
                new SpecialistSupportArea { SpecialistId = specialist.SpecialistId, SupportAreaId = a.SupportAreaId }));
            await db.SaveChangesAsync();
        }

        // Working hours of the seeded specialist (Sunday to Thursday, 9:00 to 17:00, one-hour sessions), so families can book.
        var seeded = specialistUser == null ? null : await db.Specialists.FirstOrDefaultAsync(s => s.UserId == specialistUser.Id);
        if (seeded != null && !await db.SpecialistAvailabilities.AnyAsync(a => a.SpecialistId == seeded.SpecialistId))
        {
            for (var day = DayOfWeek.Sunday; day <= DayOfWeek.Thursday; day++)
                db.SpecialistAvailabilities.Add(new SpecialistAvailability
                    { SpecialistId = seeded.SpecialistId, DayOfWeek = day, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0), SlotMinutes = 60 });
            await db.SaveChangesAsync();
        }

        // Three filled children for the seeded mother, to show the site with (only when asked for in the settings).
        if (parent != null && specialistUser != null && config.GetValue("Seed:Parent:SampleFamily", false))
            await SampleFamilySeeder.SeedAsync(db, parent, specialistUser,
                await services.GetRequiredService<Services.SpecialistDirectory>().CommissionRateAsync(),
                services.GetRequiredService<IWebHostEnvironment>().ContentRootPath);

        if (admin == null)
            logger.LogWarning("No Seed:Admin settings found, so no administrator account was created.");
    }

    private static async Task<ApplicationUser?> EnsureUserAsync(UserManager<ApplicationUser> userManager,
        IConfigurationSection section, string role, ILogger logger)
    {
        var email = section["Email"];
        var password = section["Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return null;

        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = section["FullName"] ?? role,
                PhoneNumber = section["Phone"],
                Status = "active"
            };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                logger.LogError("Could not create seed {Role} {Email}: {Errors}", role, email,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
                return null;
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
            await userManager.AddToRoleAsync(user, role);
        return user;
    }
}
