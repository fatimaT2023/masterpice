using System.Globalization;
using System.Text.Json.Nodes;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data;

// A ready family for showing the site: one mother and three children, each with a different story.
//   Omar  (3)  the family worried about his speech, wrote it down, met the specialist and follows her report at home.
//   Layan (5)  has autism and is already followed: her card, routines and home practice are filled.
//   Adam  (10 months)  ordinary follow-up: vaccines, growth, first skills.
// Everything is invented. It runs only when Seed:Parent:SampleFamily is true and the seeded mother has no children,
// and every date is counted back from today.
public class SampleFamilySeeder
{
    private readonly ApplicationDbContext db;
    private readonly ApplicationUser mother;
    private readonly Family family;
    private readonly Specialist specialist;
    private readonly string root;
    // Ten in the morning, so no message or note looks written in the middle of the night.
    private readonly DateTime now = new[] { DateTime.Now, DateTime.Today.AddHours(10) }.Min().ToUniversalTime();
    private readonly DateOnly today = DateOnly.FromDateTime(DateTime.Now);
    private readonly Dictionary<string, Activity> activities;
    private readonly List<Milestone> milestones;
    private readonly List<Vaccine> vaccines;

    private SampleFamilySeeder(ApplicationDbContext db, ApplicationUser mother, Family family, Specialist specialist, string root,
        List<Activity> activities, List<Milestone> milestones, List<Vaccine> vaccines)
    {
        (this.db, this.mother, this.family, this.specialist, this.root) = (db, mother, family, specialist, root);
        this.activities = activities.ToDictionary(a => a.ActivityKey);
        (this.milestones, this.vaccines) = (milestones, vaccines);
    }

    public static async Task SeedAsync(ApplicationDbContext db, ApplicationUser mother, ApplicationUser specialistUser, decimal commissionRate, string root)
    {
        var family = await db.Families.FirstAsync(f => f.UserId == mother.Id);
        var specialist = await db.Specialists.FirstAsync(s => s.UserId == specialistUser.Id);
        await PostsAsync(db, specialist, root);
        if (await db.Children.AnyAsync(c => c.FamilyId == family.FamilyId))
        {
            await KeepCurrentAsync(db, family, specialist);
            await TalkAsync(db, specialist, mother);
            return;
        }
        var seeder = new SampleFamilySeeder(db, mother, family, specialist, root,
            await db.Activities.ToListAsync(), await db.Milestones.ToListAsync(), await db.Vaccines.ToListAsync());
        // All or nothing: a half-filled family is never left behind.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await seeder.FillAsync(commissionRate / 100);
        await TalkAsync(db, specialist, mother);
        await transaction.CommitAsync();
    }

    // The sample mother talks with the sample specialist under two sample posts, once.
    private static async Task TalkAsync(ApplicationDbContext db, Specialist specialist, ApplicationUser mother)
    {
        var posts = await db.SpecialistPosts.Where(p => p.SpecialistId == specialist.SpecialistId).ToListAsync();
        var (words, turn) = (posts.FirstOrDefault(p => p.Title == "كيف نشجّع أول كلمات؟"), posts.FirstOrDefault(p => p.Title == "لعبة الدور"));
        if (words == null || turn == null || await db.PostComments.AnyAsync(c => c.Post.SpecialistId == specialist.SpecialistId) || await db.PostReactions.AnyAsync(r => r.Post.SpecialistId == specialist.SpecialistId)) return;
        var born = await db.Children.Where(c => c.Family.UserId == mother.Id).OrderBy(c => c.ChildId).Select(c => (DateOnly?)c.DateOfBirth).FirstOrDefaultAsync();
        PostComment Say(SpecialistPost post, ApplicationUser? parent, double hours, string text, bool named, PostComment? under = null)
        {
            var c = new PostComment { ClientId = Guid.NewGuid().ToString("N"), Post = post, UserId = parent?.Id ?? specialist.UserId, Body = text, ShowName = named, ChildBorn = parent == null ? null : born, Parent = under, CreatedAt = post.CreatedAt.AddHours(hours) };
            db.PostComments.Add(c);
            return c;
        }
        var question = Say(words, mother, 4, "كم مرة باليوم لازم نعيد الكلمة؟", false);
        Say(words, null, 7, "مش لازم عدد معيّن. وقت الأكل واللعب بكفي، المهم تكون بدون ضغط.", true, question);
        Say(turn, mother, 20, "لعبناها مبارح بالكرة، وصار يستنى دوره. شكرًا!", true);
        db.PostReactions.AddRange(new[] { words, turn }.Select(p => new PostReaction { Post = p, UserId = mother.Id, Kind = "like" }));
        db.PostReactions.Add(new PostReaction { Post = words, UserId = mother.Id, Kind = "save" });
        await db.SaveChangesAsync();
    }

    // Posts on the profile of the sample specialist, only while there are none.
    private static async Task PostsAsync(ApplicationDbContext db, Specialist specialist, string root)
    {
        if (await db.SpecialistPosts.AnyAsync(p => p.SpecialistId == specialist.SpecialistId)) return;
        (int Days, string Type, string Colour, string Figure, string Title, string Text)[] posts =
        [
            (2, "tip", "blue", "wave", "كيف نشجّع أول كلمات؟", "لما طفلكم يأشّر على إشي، قولوا اسمه بكلمة وحدة واضحة: «مي»، «كرة».\nاستنّوا كم ثانية قبل ما تعطوه إياه. هالوقت الصغير بيعطيه فرصة يحاول.\nأي محاولة بتستاهل ابتسامة، حتى لو الكلمة مش كاملة."),
            (6, "activity", "plum", "girl", "نقرأ سوا قبل النوم", "اختاروا كتاب صوره كبيرة، وخلّوا الطفل يقلّب الصفحات.\nاحكوا عن الصورة بدل ما تقرؤوا كل النص: «وين القطة؟»، «شو عم تعمل؟»\nخمس دقايق كل ليلة بتكفي."),
            (11, "question", "butter", "look", "متى نفحص السمع؟", "السمع والكلام مربوطين ببعض. إذا قلقانين من كلام طفلكم، أو حاسين إنه ما بينتبه للأصوات، اطلبوا من الدكتور فحص سمع.\nالفحص بسيط، وبيساعدنا نعرف من وين نبلّش."),
            (15, "activity", "mint", "smile", "كلمات من المطبخ", "المطبخ مليان كلمات: كاسة، ملعقة، مي، تفاح.\nسمّوا الإشي وأنتم بتمسكوه، وخلّوا الطفل يناولكم إياه.\nاختاروا ثلاث كلمات بس، وعيدوها كل يوم."),
            (20, "tip", "green", "crawl", "خمس دقايق بدون شاشة", "اختاروا وقت ثابت باليوم، وسكّروا التلفزيون والموبايل.\nاقعدوا على الأرض بمستوى الطفل، وخلّوه هو يختار اللعبة.\nاحكوا عن اللي عم يعمله بجمل قصيرة."),
            (26, "activity", "peach", "peek", "لعبة الدور", "دحرجوا الكرة لبعض وقولوا: «دوري»، وبعدين «دورك».\nهاللعبة البسيطة بتعلّم الطفل يستنى ويرد، وهاد أساس الحكي مع الناس.")
        ];
        var morning = DateTime.Today.AddHours(10).ToUniversalTime();
        db.SpecialistPosts.AddRange(posts.Select(p => new SpecialistPost
        {
            ClientId = Guid.NewGuid().ToString("N"), SpecialistId = specialist.SpecialistId, PostType = p.Type, Colour = p.Colour, Figure = p.Figure, Title = p.Title, Caption = p.Text, CreatedAt = morning.AddDays(-p.Days)
        }));
        // One with a real photo (its source is in wwwroot/home/assets/moments/SOURCE.md).
        var photo = Path.Combine(root, "wwwroot", "home", "assets", "moments", "together.jpg");
        if (File.Exists(photo))
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, "App_Data", "posts", specialist.SpecialistId.ToString()));
            var name = Guid.NewGuid().ToString("N") + ".jpg";
            File.Copy(photo, Path.Combine(folder.FullName, name));
            db.SpecialistPosts.Add(new SpecialistPost
            {
                ClientId = Guid.NewGuid().ToString("N"), SpecialistId = specialist.SpecialistId, PostType = "activity", Title = "نبني برج سوا", MediaUrl = name, CreatedAt = morning.AddDays(-31),
                Caption = "حطّوا مكعب وقولوا «دورك»، واستنّوا الطفل يحط مكعب ثاني.\nعدّوا سوا، وسمّوا الألوان وأنتم عم تبنوا.\nولما يوقع البرج، اضحكوا وابنوا من جديد."
            });
        }
        await db.SaveChangesAsync();
    }

    // The coming appointments and the plan stay in the future, however late the site is shown.
    private static async Task KeepCurrentAsync(ApplicationDbContext db, Family family, Specialist specialist)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var passed = await db.Bookings.Where(b => b.Child.FamilyId == family.FamilyId && b.ClientId.StartsWith("sample_") && b.SessionDate < today
            && (b.Status == BookingService.Confirmed || b.Status == BookingService.Requested)).ToListAsync();
        foreach (var b in passed)
        {
            (b.SessionDate, b.SessionTime) = await FreeAsync(db, specialist, today.AddDays(b.Status == BookingService.Confirmed ? 2 : 4), b.SessionTime);
            await db.SaveChangesAsync();
        }
        var plan = await db.Subscriptions.Where(s => s.FamilyId == family.FamilyId).OrderByDescending(s => s.SubscriptionId).FirstOrDefaultAsync();
        if (plan is { Status: "active" } && plan.EndDate <= today) { plan.EndDate = today.AddMonths(1); await db.SaveChangesAsync(); }
    }

    // The first free hour of the specialist from that day on (Sunday to Thursday).
    private static async Task<(DateOnly, TimeOnly)> FreeAsync(ApplicationDbContext db, Specialist specialist, DateOnly day, TimeOnly wanted)
    {
        while (true)
        {
            if (day.DayOfWeek is not (DayOfWeek.Friday or DayOfWeek.Saturday))
            {
                var taken = await db.Bookings.Where(b => b.SpecialistId == specialist.SpecialistId && b.SessionDate == day && b.Status != BookingService.Cancelled)
                    .Select(b => b.SessionTime).ToListAsync();
                foreach (var hour in new[] { wanted }.Concat(Enumerable.Range(9, 8).Select(h => new TimeOnly(h, 0))))
                    if (!taken.Contains(hour)) return (day, hour);
            }
            day = day.AddDays(1);
        }
    }

    private async Task FillAsync(decimal rate)
    {
        var plus = await db.Plans.FirstAsync(p => p.Name == "Plus");
        var subscription = new Subscription { FamilyId = family.FamilyId, PlanId = plus.PlanId, Status = "active", StartDate = today.AddDays(-12), EndDate = today.AddDays(-12).AddMonths(1) };
        db.Payments.Add(new Payment { Subscription = subscription, UserId = mother.Id, Amount = 14.18m, Currency = "JOD", Status = "paid", PaidAt = now.AddDays(-12), Reference = "SAMPLE-PLAN-1" });
        var member = await db.FamilyMembers.FirstOrDefaultAsync(m => m.FamilyId == family.FamilyId && m.UserId == mother.Id);
        if (member != null) member.Relationship = "mother";

        // Saved one by one so the pages list them in this order.
        var omar = await ChildAsync("omar", "عمر", "male", today.AddMonths(-38).AddDays(-9), "worried", null, "concern",
            ["speech"], ["speech-delay"], ["communication", "social"], ["speech", "play"], "بيحب الرز والموز", "بينام الساعة 8 ونص بعد قصة", "السيارات والحيوانات وأغاني قبل النوم");
        var layan = await ChildAsync("layan", "ليان", "female", today.AddMonths(-63).AddDays(-14), "diagnosed_following", "autism", "support",
            ["development", "sensory", "everyday"], [], ["communication", "self_help", "social"], ["speech", "sleep"], "بتحب الرز والخيار، وكل نوع لحاله بالصحن", "قصة وحدة وضو خفيف", "الرسم والألوان والقطارات");
        var adam = await ChildAsync("adam", "آدم", "male", today.AddMonths(-10).AddDays(-6), "none", null, "activities",
            [], [], ["social", "thinking"], ["growth", "play"], "بيحب الأفوكادو والبطاطا المهروسة", "غفوتين بالنهار وبيصحى مرة بالليل", "أي إشي بيطلّع صوت");

        await OmarAsync(omar, rate);
        await LayanAsync(layan);
        Adam(adam);
        await db.SaveChangesAsync();
    }

    // ================= Omar: from a worry to a plan =================

    private async Task OmarAsync(Child c, decimal rate)
    {
        Vaccines(c, "school_td", "school_opv", "td10");
        Growth(c, (12, 75.5m, 9.7m), (24, 87m, 12.1m), (30, 91.5m, 13.3m), (36, 95.5m, 14.2m), (38, 97m, 14.6m));
        Milestones(c, 30);
        Milestones(c, 36, "cdc36:language:0", "cdc36:language:1");
        Note(c, 44, "checkup", "فحص السمع", "عملنا فحص سمع قبل زيارة المختصة، والنتيجة سليمة بالأذنين.");
        Note(c, 90, "checkup", "فحص عمر 3 سنين", "الطول والوزن مناسبين. الدكتور نصحنا نتابع الكلام ونرجع بعد 3 شهور.");
        Note(c, 16, "symptom", "رشح خفيف", "رشح يومين بدون حرارة. رجع عالحضانة ثالث يوم.");

        Observation(c, 47, "concern", "عمر عمره 3 سنين وبيحكي كلمات مفردة بس، مثل «مي» و«سيارة». لما بده إشي بيسحبني من إيدي وبيأشّر عليه.",
            new("بنفهم إنه هالإشي شاغل بالكم. عمر عم يحاول يوصل فكرته بطريقته.", null,
                ["لما يأشّر على إشي، قولوا اسمه بكلمة وحدة واستنّوا خمس ثواني قبل ما تعطوه.", "خصّصوا عشر دقايق باليوم للعب بدون شاشات، واحكوا عن اللي بيعمله.", "سجّلوا الكلمات اللي بيقولها هالأسبوع عشان تورجوها للمختصة."], true),
            new("It is clear this has been on your mind. Omar is trying to tell you things in his own way.", null,
                ["When he points at something, say its name in one word and wait five seconds before giving it.", "Keep ten minutes a day for play without screens, and talk about what he is doing.", "Write down the words he says this week to show the specialist."], true));
        Observation(c, 40, "observation", "معلمة الحضانة قالت إنه بيفهم كل إشي وبينفّذ الطلب، بس ما بيرد بكلام. بيلعب جنب الأولاد أكثر ما بيلعب معهم.",
            new("ملاحظة المعلمة بتساعد كثير، لأنها بتشوفه بمكان غير البيت.", "بالبيت وبالحضانة، عمر بيفهم وبيستعمل إيديه أكثر من الكلام.",
                ["اطلبوا من المعلمة تكتبلكم موقف واحد بالأسبوع حاول فيه يحكي.", "اعزموا طفل واحد يلعب معه نص ساعة بالبيت."], true),
            new("The teacher's note helps a lot, because she sees him away from home.", "At home and at nursery, Omar understands and uses his hands more than words.",
                ["Ask the teacher to write down one moment a week when he tried to talk.", "Invite one child to play with him at home for half an hour."], true));
        Play(c, 34, "play-animal-guess", "tried", "ضحك كثير على صوت البقرة وقلّده.", ["smiled", "joined"]);
        Play(c, 17, "play-sock-character", "tried", "حكى مع الجراب أكثر ما بيحكي معنا!", ["smiled", "watched", "joined"]);
        Observation(c, 11, "observation", "استنّينا خمس ثواني مثل ما قالت المختصة، وقال «بدي مي» لأول مرة! كلمتين ورا بعض.",
            new("يا سلام! لحظة حلوة، وصبركم هو اللي أعطاه وقته ليحكي.", "الانتظار بهدوء قبل ما تعطوه الإشي عم يساعده.",
                ["كمّلوا بنفس الانتظار وقت الأكل والشرب.", "لما يقول كلمتين، ردّوا بجملة أطول شوي: «بدك مي باردة»."], false),
            new("Lovely! Your patience gave him the time he needed to say it.", "Waiting quietly before you give him something is helping him.",
                ["Keep the same waiting at meals and drinks.", "When he says two words, answer with a slightly longer sentence: “You want cold water”."], false));
        Play(c, 6, "play-clap-pattern", "tried", "قلّد التصفيق وقال «كمان».", ["joined", "smiled"]);
        Play(c, 3, "play-toy-adventure", "tried", "السيارة راحت تزور الدب، وعمر قال «باي باي دب».", ["smiled", "joined"]);
        Observation(c, 1, "observation", "اليوم عند تيتا كان في ناس كثير وضل ساكت. لما رجعنا عالبيت ولعبنا لحالنا رجع يحكي.",
            new("الأماكن المليانة ناس بتكون متعبة لطفل لسا بيدوّر على كلماته.", "عمر بيحكي أكثر لما يكون المكان هادي ومع شخص واحد.",
                ["بالزيارة الجاية، خذوا معكم لعبته وابدأوا بزاوية هادية مع تيتا لحالها.", "بلّشوا يومكم بخمس دقايق لعب وحكي قبل ما تطلعوا."], false),
            new("A room full of people is tiring for a child who is still looking for his words.", "Omar talks more in a quiet place with one person.",
                ["On the next visit, bring his toy and start in a quiet corner with his grandmother.", "Start the day with five minutes of play and talk before you go out."], false));

        // The finished visit: paid, with notes, a report, the family's follow-up and a review.
        var day = today.AddDays(-20);
        while (day.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday) day = day.AddDays(-1);
        var (visitDay, hour) = await FreeAsync(db, specialist, day, new TimeOnly(11, 0));
        var visitAt = visitDay.ToDateTime(hour).ToUniversalTime();
        var visit = Appointment(c, "sample_omar_first", visitDay, hour, "online", BookingService.Completed,
            "عمر عمره 3 سنين وبيحكي كلمات مفردة. بيفهم علينا بس بيأشّر بدل ما يحكي. فحص السمع سليم.", visitAt.AddDays(-6),
            ("specialist", "accept", visitAt.AddDays(-5)), ("parent", "pay", visitAt.AddDays(-4)), ("specialist", "complete", visitAt.AddHours(1)), ("parent", "review", visitAt.AddDays(1)));
        Paid(visit, rate, visitAt.AddDays(-4), "pending", "SAMPLE-SESSION-1");
        db.SessionNotes.Add(new SessionNote
        {
            Booking = visit, CompletedAt = visitAt.AddHours(1),
            Notes = "تواصل بصري جيد مع والدته. استعمل الإشارة أكثر من الكلام. نفّذ طلبين من خطوة واحدة.",
            Observations = "كلمات مفردة، حوالي 30 كلمة حسب الأم. قلّد أصوات الحيوانات بسهولة.", NextSteps = "متابعة بعد شهر مع قائمة الكلمات."
        });
        db.Reviews.Add(new Review { Booking = visit, Rating = 5, Comment = "سمعتنا بهدوء، وطلعنا بخطوات واضحة نعملها بالبيت.", CreatedAt = visitAt.AddDays(1) });
        var report = new Report
        {
            Booking = visit, Status = "submitted", SubmittedAt = visitAt.AddDays(1),
            Summary = "عمر طفل متواصل وفضولي، بيفهم كلام عيلته وبيشارك باللعب. حاليًا بيعتمد على الإشارة وكلمات مفردة. منركّز بالشهر الجاي على إعطائه وقت ليحكي، وعلى الجمل من كلمتين.",
            Observations = "بيفهم الطلبات البسيطة وبينفّذها.\nبيستعمل الإشارة وسحب الإيد ليطلب.\nبيقلّد الأصوات والحركات وقت اللعب.",
            FollowUpPlan = "جلسة متابعة بعد شهر، ومعكم قائمة بالكلمات الجديدة.",
            DataJson = new JsonObject
            {
                ["nextSteps"] = "اكتبوا كل كلمة جديدة مع تاريخها.", ["specialistNote"] = "شغلكم بالبيت هو أهم جزء بالخطة. خمس دقايق كل يوم أحسن من ساعة مرة بالأسبوع.",
                ["areasDiscussed"] = new JsonArray("speech", "everyday"),
                ["homeActivities"] = new JsonArray(new JsonObject { ["kind"] = "together", ["id"] = "play-animal-guess", ["title"] = activities["play-animal-guess"].TitleEn }, new JsonObject { ["kind"] = "together", ["id"] = "play-sock-character", ["title"] = activities["play-sock-character"].TitleEn })
            }.ToJsonString()
        };
        string[] steps = ["استنّوا خمس ثواني بعد ما تسألوه، قبل ما تساعدوه.", "سمّوا الأشياء بكلمة أو كلمتين وقت الأكل واللبس.", "العبوا لعبة فيها دور: مرة إلكم ومرة لعمر، خمس دقايق باليوم."];
        for (var i = 0; i < steps.Length; i++) report.ReportRecommendations.Add(new ReportRecommendation { OrderNo = i + 1, Text = steps[i] });
        var follow = new ReportFollowUp { Report = report, Note = "الانتظار نجح معنا كثير. لعبة الدور لسا بيزهق منها بسرعة.", ReminderDate = today.AddDays(5), UpdatedAt = now.AddDays(-4) };
        string[] answers = ["tried", "tried", "question"];
        foreach (var (step, i) in report.ReportRecommendations.OrderBy(r => r.OrderNo).Select((r, i) => (r, i)))
            follow.FollowUpResponses.Add(new FollowUpResponse { ReportRecommendation = step, Status = answers[i] });
        db.AddRange(report, follow);
        await db.SaveChangesAsync();

        // The next visit: confirmed and paid, so its online room can be opened.
        var (nextDay, nextHour) = await FreeAsync(db, specialist, today.AddDays(2), new TimeOnly(11, 0));
        var next = Appointment(c, "sample_omar_next", nextDay, nextHour, "online", BookingService.Confirmed, "متابعة بعد شهر. صار يقول كلمتين ورا بعض، وبدنا نسأل عن لعبة الدور.", now.AddDays(-5),
            ("specialist", "accept", now.AddDays(-4)), ("parent", "pay", now.AddDays(-4)));
        Paid(next, rate, now.AddDays(-4), "held", "SAMPLE-SESSION-2");

        var talk = Follow(c, "sample_thread_omar", visitAt.AddDays(1), observations: true, activities: true);
        Say(talk, true, visitAt.AddDays(2), "مرحبا دكتورة لينا، بلّشنا بخطوة الانتظار خمس ثواني. نعدّ بصوت ولا بقلبنا؟");
        Say(talk, false, visitAt.AddDays(2).AddHours(3), "أهلا سارة. بقلبكم أحسن، وابتسموله وإنتو مستنيين عشان يعرف إنه دوره.");
        Say(talk, true, now.AddDays(-11), "اليوم قال «بدي مي»! أول مرة كلمتين ورا بعض 🎉");
        Say(talk, false, now.AddDays(-11).AddHours(2), "خبر بيفرّح! اكتبوها بسجل النمو مع التاريخ. هلّق جرّبوا نفس الإشي مع «كمان» و«بدي».");
        Say(talk, false, now.AddHours(-20), "قبل موعدنا الجاي، ابعتولي 5 كلمات جديدة لاحظتوها هالأسبوع.");
        Read(talk, parent: 4, bySpecialist: 5);

        Notice(c, visitAt.AddDays(1), true, "report", "Your specialist’s report is ready", "Read the summary and recommendations, then mark what you tried at home.", "Bookings");
        Notice(c, now.AddDays(-4), true, "booking", "Appointment confirmed", specialist.User.FullName + " confirmed the session on " + BookingService.DateText(nextDay) + ".", "Bookings");
        Notice(c, now.AddHours(-20), false, "message", "New message from your specialist", specialist.User.FullName + " sent a message.", "Messages?thread=sample_thread_omar");
        Photo(c, "omar-park", "يوم بالحديقة", "ركض ورا الحمام وضل يقول «طير، طير».", 25);
        Photo(c, "omar-blocks", "أطول برج عملناه", "بنيناه سوا، حجر إله وحجر إلي.", 8);
    }

    // ================= Layan: autism, already followed =================

    private async Task LayanAsync(Child c)
    {
        c.ChildDiagnoses.Add(new ChildDiagnosis { DiagnosisName = "Autism", DiagnosedOn = c.DateOfBirth.AddMonths(41), Note = "شخّصها فريق نمو الأطفال، وبتتابع مع أخصائية نطق." });
        Vaccines(c, "school_td", "school_opv", "td10");
        Growth(c, (24, 85.5m, 11.7m), (36, 94.5m, 13.8m), (48, 102m, 16m), (60, 109m, 18.1m));
        Milestones(c, 48);
        Milestones(c, 60, "cdc60:language:1", "cdc60:social:0");
        Note(c, 60, "checkup", "فحص نظر للروضة", "النظر سليم، والفحص الجاي بعد سنة.");
        Note(c, 130, "other", "حساسية من الصوف", "بتتضايق من الأواعي الصوف. بنلبسها قطن وبنقصّ الملصقات من جوّا.");

        Observation(c, 21, "observation", "بالسوبرماركت كان في صوت عالي، حطّت إيديها على أذانيها وصارت تبكي. طلعنا برّا وهدّت بعد عشر دقايق.",
            new("كانت لحظة صعبة عليها وعليكم، وطلوعكم برّا ريّحها.", null,
                ["روحوا بوقت هادي، مثل أول الصبح، ولزيارة قصيرة.", "ورجوها قبل ما تطلعوا بطاقة «أولًا السوق، بعدين الحديقة»."], false),
            new("It was a hard moment for her and for you, and stepping outside gave her relief.", null,
                ["Go at a quiet time, such as early morning, and keep the visit short.", "Before you leave, show her a “first the shop, then the park” card."], false));
        Play(c, 13, "play-draw-world", "tried", "رسمت بيتنا وفيه شمس كبيرة، وسمّت كل لون.", ["smiled", "joined"]);
        Observation(c, 8, "observation", "استعملنا بطاقة «أولًا نلبس، بعدين حديقة»، ولبست بدون بكاء لأول مرة من أسبوع.",
            new("صباح أهدى إلكم كلكم! البطاقة خلّتها تعرف شو الجاي.", "لما ليان تعرف الخطوة الجاية، الانتقال بيكون أهدى.",
                ["استعملوا نفس البطاقة كل يوم الصبح، بنفس المكان.", "زيدوا بطاقة ثانية لوقت النوم."], false),
            new("A calmer morning for all of you! The card let her know what comes next.", "When Layan knows the next step, changes are calmer.",
                ["Use the same card every morning, in the same place.", "Add a second card for bedtime."], false));
        Play(c, 5, "play-build-town", "tried", "رتّبت البيوت حسب اللون، وحطّت بيت «تيتا» جنب بيتنا.", ["watched", "joined"]);
        Play(c, 2, "play-sound-detective", "later", "كانت تعبانة، وقّفنا بكير.", ["watched"]);

        // Waiting for the specialist: she can accept it while the site is being shown.
        var (day, hour) = await FreeAsync(db, specialist, today.AddDays(4), new TimeOnly(10, 0));
        Appointment(c, "sample_layan_request", day, hour, "in-person", BookingService.Requested, "ليان عندها توحّد وبتبدأ المدرسة السنة الجاية. بدنا نساعدها تطلب المساعدة بالكلام أو بالصور لما تكون بالصف.", now.AddDays(-1));

        Photo(c, "layan-house", "بيتنا", "رسمتها لحالها، وقالت: هاد بابا بيستنّاني.", 13);
        Photo(c, "layan-rainbow", "قوس قزح ليان", "سمّت الألوان كلها بالترتيب.", 4);
    }

    // What only autism support uses: her card for others, the picture boards and the home practice.
    private void Autism(JsonObject profile)
    {
        JsonObject Signed(JsonObject o, int daysAgo)
        {
            o["id"] = Guid.NewGuid().ToString(); o["createdAt"] = Iso(now.AddDays(-daysAgo)); o["updatedAt"] = Iso(now.AddDays(-daysAgo));
            o["updatedBy"] = mother.Id; o["updatedByName"] = mother.FullName; return o;
        }
        string[] sections = ["name", "communication", "loves", "senses", "calm", "daily", "safety", "strengths", "people"];
        profile["aboutMe"] = new JsonObject
        {
            ["version"] = 1, ["revision"] = 1, ["cursor"] = 9, ["updatedAt"] = Iso(now.AddDays(-15)), ["updatedBy"] = mother.Id, ["updatedByName"] = mother.FullName,
            ["sectionsDone"] = new JsonArray(sections.Select(s => (JsonNode)s).ToArray()),
            ["sections"] = new JsonObject
            {
                ["name"] = new JsonObject { ["nickname"] = "لولو" },
                ["communication"] = new JsonObject
                {
                    ["ways"] = new JsonArray("few", "pictures", "hand"), ["yes"] = "بتهز راسها وبتقول «آه»", ["no"] = "بتقول «لا» وبتبعد إيدها", ["more"] = "«كمان»",
                    ["stop"] = "بترفع إيدها", ["help"] = "بتجيب الغرض وبتحطه بإيدي", ["drink"] = "بتأشّر على كاستها الزرقا", ["understands"] = new JsonArray("short", "picture", "wait")
                },
                ["loves"] = new JsonObject { ["ideas"] = new JsonArray("drawing", "music"), ["activities"] = "الرسم وترتيب الألوان", ["toys"] = "المكعبات والبازل", ["foods"] = "الرز والخيار", ["places"] = "الحديقة القريبة", ["interests"] = "الألوان والقطارات" },
                ["senses"] = new JsonObject { ["sound"] = "bothers", ["soundNote"] = "المكنسة والأماكن المزدحمة", ["light"] = "okay", ["touch"] = "bothers", ["touchNote"] = "الصوف والملصقات", ["movement"] = "seeks", ["movementNote"] = "بتحب المرجيحة", ["crowds"] = "bothers" },
                ["calm"] = new JsonObject { ["signs"] = new JsonArray("ears", "quiet"), ["early"] = "بتبطّل ترد وبتقرّب على الحيط", ["helps"] = "مكان هادي، سماعات، ونعدّ سوا لعشرة", ["avoid"] = "ما ترفعوا صوتكم وما تمسكوها فجأة", ["overwhelms"] = "أصوات كثيرة مع بعض" },
                ["daily"] = new JsonObject { ["eating"] = "الأكل كل نوع لحاله بالصحن", ["sleeping"] = "قصة وحدة وضو خفيف", ["dressing"] = "بطاقة فيها خطوتين", ["out"] = "نحكيلها وين رايحين قبل بعشر دقايق" },
                ["safety"] = new JsonObject { ["wanders"] = "sometimes", ["tips"] = "امسكوا إيدها جنب الشارع" },
                ["strengths"] = new JsonObject { ["strengths"] = "ذاكرة قوية، وبتعرف الألوان والأرقام", ["proud"] = "كتبت اسمها لحالها" },
                ["people"] = new JsonObject { ["school"] = "روضة قريبة من البيت", ["trusted"] = "ماما، بابا، تيتا" }
            }
        };
        var practice = Signed(new JsonObject { ["text"] = "نعرض بطاقة «أولًا، بعدين» قبل كل انتقال، ونستنّى لحد ما تطلّع عليها.", ["source"] = new JsonObject { ["kind"] = "family_reported_specialist", ["specialist"] = "أخصائية الروضة" }, ["paused"] = false }, 18);
        JsonObject Log(int days, string result, string note) => Signed(new JsonObject { ["practiceId"] = practice["id"]!.GetValue<string>(), ["result"] = result, ["note"] = note }, days);
        profile["supportJourney"] = new JsonObject
        {
            ["version"] = 1, ["revision"] = 1, ["updatedAt"] = Iso(now.AddDays(-3)), ["updatedBy"] = mother.Id, ["updatedByName"] = mother.FullName,
            ["visits"] = new JsonArray(), ["care"] = new JsonArray(), ["seenReports"] = new JsonArray(),
            ["practices"] = new JsonArray(practice),
            ["logs"] = new JsonArray(Log(12, "tried", "طلّعت على البطاقة وقامت لحالها."), Log(8, "tried", "لبست بدون بكاء."), Log(3, "tried", "نجحت وقت النوم كمان.")),
            ["moments"] = new JsonArray(Signed(new JsonObject { ["before"] = "صوت عالي بالسوبرماركت", ["during"] = "غطّت أذانيها وبكت", ["helped"] = "طلعنا برّا وعدّينا لعشرة" }, 21)),
            ["wins"] = new JsonArray(Signed(new JsonObject { ["text"] = "سلّمت على جارتنا بإيدها لحالها." }, 10), Signed(new JsonObject { ["text"] = "طلبت «كمان» بالكلام مش بالإشارة." }, 4)),
            ["boards"] = new JsonArray(
                Signed(new JsonObject { ["first"] = "نغسل إيدينا", ["then"] = "نلعب", ["day"] = "", ["firstIcon"] = "wash", ["thenIcon"] = "play" }, 14),
                Signed(new JsonObject { ["first"] = "نلبس", ["then"] = "الحديقة", ["day"] = "نفطر\nنلبس\nالروضة\nنرسم\nننام", ["firstIcon"] = "dress", ["thenIcon"] = "outside" }, 9))
        };
    }

    // ================= Adam: ordinary follow-up =================

    private void Adam(Child c)
    {
        // The third oral polio dose is left out on purpose: the vaccine page shows what is missing.
        Vaccines(c, "opv3");
        Growth(c, (0, 50.2m, 3.4m), (2, 58m, 5.6m), (4, 63.8m, 7m), (6, 67.8m, 7.9m), (9, 72.3m, 8.9m), (10, 73.6m, 9.2m));
        Milestones(c, 6);
        Milestones(c, 9, "cdc9:movement:1");
        Note(c, 30, "checkup", "فحص عمر 9 شهور", "نموه ممتاز. الفحص الجاي بعمر السنة.");
        Observation(c, 19, "observation", "قعد لحاله على الأرض ومسك لعبتين مع بعض، وضل يخبطهم ويضحك.",
            new("لحظة بتضحّك! الأصوات اللي بيعملها بإيديه عم تعجبه.", null,
                ["حطّوا قدامه علبتين خفاف يخبطهم سوا.", "قلّدوا خبطته واستنّوا يرد عليكم."], false),
            new("What a fun moment! He loves the sounds he can make with his own hands.", null,
                ["Put two light boxes in front of him to bang together.", "Copy his banging and wait for him to answer you."], false));
        Play(c, 9, "play-book-find", "tried", "ضل يخبط على صورة القطة.", ["watched", "smiled"]);
        Play(c, 4, "play-wave-hello", "tried", "لوّح لبابا وهو طالع من الباب!", ["smiled", "joined"]);
        Observation(c, 2, "observation", "صار يحبي من الصالون للمطبخ لحاله، ووقف وهو ماسك الكنباية.",
            new("البيت كله صار إله! بيبيّن قديش مبسوط بحركته.", "آدم بيتشجّع يتحرك لما يكون حدا قدامه.",
                ["حطّوا لعبته المفضّلة على طرف الكنباية ليمشي وهو ماسك.", "سكّروا الدرج والأدراج الواطية وثبّتوا الأشياء اللي ممكن توقع."], false),
            new("The whole house is his now! You can see how much he enjoys moving.", "Adam moves more when someone is in front of him.",
                ["Put his favourite toy at the end of the sofa so he walks while holding on.", "Close off the stairs and low drawers, and fix anything that could fall."], false));
        Photo(c, "adam-sitting", "قعد لحاله", "أول مرة بدون مخدة وراه.", 40);
        Photo(c, "adam-crawl", "وين رايح؟", "حبى ورا الطابة بكل البيت.", 6);
    }

    // ================= the rows, in the shapes the pages save =================

    private sealed record Reply(string Text, string? Pattern, string[] Steps, bool Specialist);

    private static string Iso(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc).ToString("o");
    private static string Day(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task<Child> ChildAsync(string key, string name, string gender, DateOnly born, string situation, string? focus, string goal,
        string[] areas, string[] topics, string[] playFocus, string[] goals, string eating, string sleeping, string interests)
    {
        static JsonArray List(string[] values) => new(values.Select(v => (JsonNode)v).ToArray());
        var autism = focus == "autism";
        var baby = born > today.AddMonths(-12);
        var start = now.AddDays(-50);
        var answers = new JsonObject();
        foreach (var (id, value) in new (string, JsonNode)[]
        {
            ("birth.termStatus", "term"), ("about.siblings", "2"), ("about.caregiver", baby ? "parents" : "nursery"), ("birth.weeks", "no"), ("birth.delivery", "vaginal"),
            ("birth.weightGrams", "no"), ("birth.lengthCm", "no"), ("birth.nicu", "no"), ("birth.complications", "no"), ("health.allergies", "no"), ("health.conditions", autism ? "yes" : "no"),
            ("health.medicines", "no"), ("health.hospital", "no"), ("health.hearing", "no"), ("health.vision", "no"), ("health.instructions", "no"), ("vaccinations.status", "review"),
            ("feeding.meals", "comfortable"), ("feeding.preferences", "no"), ("feeding.difficulty", "no"), ("sleep.naps", "no"), ("sleep.helps", "no"), ("sleep.hard", "no"),
            ("feeding.solids", "yes"), ("play.focus", List(playFocus)), ("family.history", "no"), ("family.support", "no"), ("goals.choices", List(goals))
        }) answers[id] = new JsonObject { ["value"] = value, ["details"] = id == "health.conditions" && autism ? "توحّد" : "" };

        foreach (var (id, words) in new[] { ("feeding.preferences", eating), ("sleep.helps", sleeping), ("play.interests", interests) })
            answers[id] = new JsonObject { ["value"] = "yes", ["details"] = words };

        var status = situation switch { "worried" => "concerns", "none" => "monitoring", _ => "diagnosed" };
        var profile = new JsonObject
        {
            ["createdBy"] = mother.Id, ["relationship"] = "mother", ["ageProfileVersion"] = 2, ["bornBeforeDueDate"] = "no", ["expectedDueDate"] = "",
            ["updatedBy"] = mother.Id, ["initialGoal"] = goal, ["setupCompletedAt"] = Iso(start), ["supportGuideReviewedAt"] = Iso(start),
            ["backgroundHistory"] = new JsonObject
            {
                ["version"] = 2, ["answers"] = answers, ["cursor"] = "summary", ["allergies"] = new JsonObject { ["has"] = "no", ["details"] = "" },
                ["medication"] = new JsonObject { ["has"] = "no", ["details"] = "" }, ["birth"] = new JsonObject { ["termStatus"] = "term", ["delivery"] = "vaginal", ["nicu"] = "no", ["complications"] = "no" },
                ["goals"] = new JsonObject { ["choices"] = List(goals), ["details"] = "" }, ["updatedAt"] = Iso(start), ["updatedBy"] = mother.Id
            },
            ["supportDiscovery"] = new JsonObject
            {
                ["version"] = 1, ["status"] = status, ["diagnosed"] = autism ? new JsonArray("autism") : new JsonArray(), ["diagnosisNote"] = "", ["following"] = autism ? "yes" : null,
                ["areas"] = List(areas), ["topics"] = List(topics), ["monitoring"] = situation == "none", ["priorities"] = new JsonArray(),
                ["autismAreas"] = autism ? new JsonArray("communication", "routines", "sensory") : new JsonArray(),
                ["revision"] = 1, ["createdAt"] = Iso(start), ["updatedAt"] = Iso(start), ["updatedBy"] = mother.Id
            },
            ["supportProfile"] = new JsonObject { ["version"] = 1, ["situation"] = situation, ["focus"] = focus, ["setAt"] = Iso(start), ["setBy"] = mother.Id, ["updatedAt"] = Iso(start) }
        };
        if (autism) Autism(profile);
        var child = new Child
        {
            ClientId = "sample_" + key, Name = name, Gender = gender, DateOfBirth = born, FamilyId = family.FamilyId, SupportSituation = situation,
            ProfileJson = profile.ToJsonString(), CreatedAt = start, UpdatedAt = now.AddDays(-3)
        };
        db.Children.Add(child);
        await db.SaveChangesAsync();
        return child;
    }

    private JsonObject Signed(JsonObject record)
    {
        foreach (var key in new[] { "createdBy", "updatedBy" }) record[key] = mother.Id;
        foreach (var key in new[] { "createdByName", "updatedByName" }) record[key] = mother.FullName;
        return record;
    }

    private static string NewId(string prefix) => prefix + "_" + Guid.NewGuid();

    private Observation Entry(Child c, string id, DateTime at, string type, string text, JsonObject data)
    {
        var on = DateOnly.FromDateTime(at);
        var months = (on.Year - c.DateOfBirth.Year) * 12 + on.Month - c.DateOfBirth.Month - (on.Day < c.DateOfBirth.Day ? 1 : 0);
        data["type"] = type; data["text"] = text; data["createdAt"] = Iso(at); data["ageBasis"] = "date-of-birth";
        data["chronologicalAgeMonths"] = months; data["ageDays"] = on.DayNumber - c.DateOfBirth.AddMonths(months).DayNumber;
        var row = new Observation { ClientId = id, ChildId = c.ChildId, ObservationType = type, Text = text, CreatedAt = at, UpdatedAt = at, DataJson = Signed(data).ToJsonString() };
        db.Observations.Add(row);
        return row;
    }

    private void Observation(Child c, int daysAgo, string type, string text, Reply arabic, Reply english)
    {
        var at = now.AddDays(-daysAgo).AddHours(-2);
        var row = Entry(c, NewId("note"), at, type, text, new JsonObject { ["sourcePage"] = "GrowthJournal" });
        foreach (var (language, r) in new[] { ("ar", arabic), ("en", english) })
            db.NoteReplies.Add(new NoteReply
            {
                Observation = row, Language = language, Reply = r.Text, Pattern = r.Pattern, Steps = string.Join('\n', r.Steps),
                SuggestSpecialist = r.Specialist, Model = "sample", CreatedAt = at.AddMinutes(1)
            });
    }

    private void Play(Child c, int daysAgo, string key, string outcome, string note, string[] noticed)
    {
        var activity = activities[key];
        var at = now.AddDays(-daysAgo).AddHours(-1);
        var day = DateOnly.FromDateTime(at.ToLocalTime());
        var id = "daily_" + c.ClientId + "_" + Day(day);
        var label = outcome switch { "later" => "Maybe later", "not-for-us" => "Not for us", _ => "We tried it" };
        Entry(c, id, at, "daily-moment", activity.TitleEn + " — " + label + "\n" + note, new JsonObject
        {
            ["isExtra"] = false, ["sourcePage"] = "DailyActivity", ["day"] = Day(day), ["activityId"] = key, ["activityTitle"] = activity.TitleEn, ["difficulty"] = 1,
            ["outcome"] = outcome, ["note"] = note, ["noticed"] = new JsonArray(noticed.Select(n => (JsonNode)n).ToArray())
        });
        db.ChildActivities.Add(new ChildActivity { ClientId = id, ChildId = c.ChildId, ActivityId = activity.ActivityId, ActivityDate = day, Outcome = outcome, Note = note });
    }

    private void Note(Child c, int daysAgo, string category, string title, string details) => db.HealthNotes.Add(new HealthNote
    {
        ClientId = NewId("health"), ChildId = c.ChildId, NoteDate = today.AddDays(-daysAgo), Category = category, Title = title, Details = details,
        UpdatedAt = now.AddDays(-daysAgo), DataJson = Signed([]).ToJsonString()
    });

    private void Growth(Child c, params (int Months, decimal Height, decimal Weight)[] rows)
    {
        foreach (var (months, height, weight) in rows)
        {
            var on = c.DateOfBirth.AddMonths(months).AddDays(3);
            db.GrowthMeasurements.Add(new GrowthMeasurement
            {
                ClientId = NewId("growth"), ChildId = c.ChildId, MeasuredOn = on, HeightCm = height, WeightKg = weight,
                UpdatedAt = on.ToDateTime(new TimeOnly(9, 0)), DataJson = Signed([]).ToJsonString()
            });
        }
    }

    // Every dose due by now, except the ones named.
    private void Vaccines(Child c, params string[] missing)
    {
        foreach (var v in vaccines.Where(v => !missing.Contains(v.ScheduleKey)))
        {
            var on = c.DateOfBirth.AddMonths(v.DueAgeMonths).AddDays(v.DueAgeMonths == 0 ? 2 : 5);
            if (on > today) continue;
            db.ChildVaccinations.Add(new ChildVaccination
            {
                ClientId = NewId("vaccine"), ChildId = c.ChildId, VaccineId = v.VaccineId, VaccineName = v.NameEn, DateGiven = on, Provider = "مركز صحي إربد", Note = "",
                UpdatedAt = on.ToDateTime(new TimeOnly(10, 0)), DataJson = Signed([]).ToJsonString()
            });
        }
    }

    private void Milestones(Child c, int months, params string[] notYet)
    {
        foreach (var m in milestones.Where(m => m.AgeMonths == months))
            db.ChildMilestones.Add(new ChildMilestone { ChildId = c.ChildId, MilestoneId = m.MilestoneId, Status = notYet.Contains(m.MilestoneKey) ? "not_yet" : "yes", CheckedAt = now.AddDays(-7) });
    }

    private Booking Appointment(Child c, string id, DateOnly day, TimeOnly time, string type, string status, string reason, DateTime asked, params (string By, string Action, DateTime At)[] later)
    {
        var history = new JsonArray(new JsonObject { ["at"] = Iso(asked), ["by"] = "parent", ["action"] = "requested", ["date"] = BookingService.DateText(day), ["time"] = BookingService.TimeText(time) });
        foreach (var (by, action, at) in later) history.Add(new JsonObject { ["at"] = Iso(at), ["by"] = by, ["action"] = action });
        var data = new JsonObject { ["durationMinutes"] = 60, ["roomName"] = "Rafiq-" + Guid.NewGuid(), ["history"] = history };
        foreach (var (_, action, at) in later)
            if (action == "accept") data["acceptedAt"] = Iso(at);
            else if (action == "complete") data["completedAt"] = Iso(at);
        var booking = new Booking
        {
            ClientId = id, ChildId = c.ChildId, UserId = mother.Id, SpecialistId = specialist.SpecialistId, SessionDate = day, SessionTime = time, ConsultationType = type,
            Status = status, Reason = reason, Price = specialist.SessionFee, CreatedAt = asked, UpdatedAt = later.Length == 0 ? asked : later[^1].At, DataJson = data.ToJsonString()
        };
        db.Bookings.Add(booking);
        return booking;
    }

    // No Method: the pages call it a "Demo payment". No money moved and no gateway was asked.
    private void Paid(Booking b, decimal rate, DateTime at, string payout, string reference)
    {
        var commission = Math.Round(b.Price * rate, 2);
        db.Payments.Add(new Payment
        {
            Booking = b, UserId = mother.Id, Amount = b.Price, Currency = specialist.Currency, Status = "paid", CommissionRate = rate, Commission = commission,
            SpecialistNet = b.Price - commission, PayoutStatus = payout, PaidAt = at, Reference = reference
        });
    }

    private Conversation Follow(Child c, string id, DateTime asked, bool observations, bool activities)
    {
        var since = new JsonObject();
        if (observations) since["observations"] = Iso(asked);
        if (activities) since["activities"] = Iso(asked);
        db.CareConnections.Add(new CareConnection
        {
            ChildId = c.ChildId, SpecialistId = specialist.SpecialistId, UserId = mother.Id, Status = "active", ShareObservations = observations, ShareActivities = activities,
            RequestedAt = asked, RespondedAt = asked.AddHours(4), UpdatedAt = asked.AddHours(4),
            DataJson = new JsonObject
            {
                ["requestId"] = Guid.NewGuid().ToString(), ["scopeSince"] = since, ["sharingSince"] = Iso(asked), ["allowActivityGuidance"] = true, ["includeEarlierRecords"] = true,
                ["previousRelationshipSince"] = null, ["relationshipReportedBy"] = mother.Id, ["acceptedAt"] = Iso(asked.AddHours(4))
            }.ToJsonString()
        });
        var talk = new Conversation { ClientId = id, ChildId = c.ChildId, SpecialistId = specialist.SpecialistId, UserId = mother.Id, CreatedAt = asked, UpdatedAt = asked };
        db.Conversations.Add(talk);
        return talk;
    }

    private void Say(Conversation talk, bool parent, DateTime at, string text)
    {
        talk.Messages.Add(new Message { ClientId = NewId("message"), UserId = parent ? mother.Id : specialist.UserId, Body = text, SentAt = at });
        talk.UpdatedAt = at;
    }

    // How many messages each side has opened (MessagingService.MarkRead).
    private void Read(Conversation talk, int parent, int bySpecialist)
    {
        string mine = "parent:" + mother.Id, hers = "specialist:" + specialist.ClientId;
        talk.DataJson = new JsonObject
        {
            ["readAt"] = new JsonObject { [mine] = Iso(now.AddDays(-10)), [hers] = Iso(talk.UpdatedAt) },
            ["readCounts"] = new JsonObject { [mine] = parent, [hers] = bySpecialist }
        }.ToJsonString();
    }

    private void Notice(Child c, DateTime at, bool read, string type, string title, string text, string link)
    {
        var readBy = new JsonObject { [specialist.UserId] = true };
        if (read) readBy[mother.Id] = true;
        db.Notifications.Add(new Notification
        {
            ClientId = "n_" + Guid.NewGuid().ToString("N"), Type = type, ChildId = c.ChildId, Title = title, Body = text, Link = link, UserId = specialist.UserId,
            CreatedAt = at, DataJson = new JsonObject { ["readBy"] = readBy }.ToJsonString()
        });
    }

    // Drawn pictures (Data/SeedData/album), copied to the private album folder like an uploaded photo.
    private void Photo(Child c, string file, string title, string caption, int daysAgo)
    {
        var source = Path.Combine(root, "Data", "SeedData", "album", file + ".png");
        if (!File.Exists(source)) return;
        var id = Guid.NewGuid().ToString("N");
        var folder = Path.Combine(root, "App_Data", "album", c.ChildId.ToString(CultureInfo.InvariantCulture));
        Directory.CreateDirectory(folder);
        File.Copy(source, Path.Combine(folder, id + ".png"));
        db.AlbumPhotos.Add(new AlbumPhoto
        {
            ClientId = id, ChildId = c.ChildId, ImageUrl = id + ".png", FileName = file + ".png", Title = title, Caption = caption, TakenOn = today.AddDays(-daysAgo),
            ContentType = "image/png", SizeBytes = new FileInfo(source).Length, UploadedByUserId = mother.Id, UploadedByName = mother.FullName, CreatedAt = now.AddDays(-daysAgo)
        });
    }
}
