using MasterpieceMVC.Models;

namespace MasterpieceMVC.Services;

/// <summary>One page of the specialist or admin workspace, in both languages.</summary>
/// <param name="Children">Pages opened from this one (they have no link of their own, but this link stays marked).</param>
public record StaffPage(string Action, string English, string Arabic, string HintEnglish, string HintArabic, string Icon, params string[] Children)
{
    public bool Holds(string action) => Action == action || Children.Contains(action);
}

/// <summary>One icon of the side bar. Its panel lists the pages.</summary>
public record StaffArea(string Key, string English, string Arabic, string Icon, StaffPage[] Pages)
{
    public bool Holds(string action) => Pages.Any(p => p.Holds(action));
}

/// <summary>
/// The menu of the specialist and admin workspaces. It is written once, here: the side bar, its panels,
/// the bottom bar on phones and the tabs under the page title are all drawn from it (StaffNavViewComponent).
/// </summary>
public static class StaffMenu
{
    public static readonly StaffArea[] Specialist =
    [
        new("today", "Today", "اليوم", Home,
        [
            new("SpecialistDashboard", "Dashboard", "الرئيسية", "Your next step", "خطوتك التالية", Home),
            new("SpecialistBookings", "Bookings", "المواعيد", "Requests and sessions", "الطلبات والجلسات", Check, "BookingDetails", "Consultation", "ReportForm"),
            new("Schedule", "Schedule", "التقويم", "Your month and your notes", "شهرك وملاحظاتك", Calendar),
            new("Clients", "Past sessions", "الجلسات السابقة", "Children you have met", "الأطفال الذين قابلتهم", History),
        ]),
        new("families", "Families", "العائلات", People,
        [
            new("Messages", "Messages", "الرسائل", "Talk with parents", "تواصل مع الأهل", Message),
            new("FollowUp", "Ongoing follow-up", "المتابعة المستمرة", "Children you follow", "الأطفال الذين تتابعهم", Heart),
        ]),
        new("practice", "My practice", "عيادتي", Badge,
        [
            new("Posts", "My profile", "ملفي العام", "What families see, and your posts", "ما تراه العائلات ومنشوراتك", Badge),
            new("Profile", "Profile details", "بيانات الملف", "Bio, price and certificates", "النبذة والسعر والشهادات", Picture),
            new("ProfileLook", "Profile look", "شكل الملف", "Colours, cover and order", "الألوان والغلاف والترتيب", Palette),
            new("Availability", "Availability", "أوقات العمل", "Days and hours", "الأيام والساعات", Clock),
            new("Earnings", "Earnings", "الأرباح", "Sessions and monthly transfers", "الجلسات والتحويل الشهري", Wallet),
            new("TeamMessages", "RAFIQ team", "فريق رفيق", "Write to the administration", "تواصل مع الإدارة", Message),
        ]),
    ];

    public static readonly StaffArea[] Admin =
    [
        new("overview", "Overview", "نظرة عامة", Home,
        [
            new("AdminDashboard", "Dashboard", "الرئيسية", "What needs you today", "ما يحتاجك اليوم", Home),
            new("ReportsAnalytics", "Reports", "التقارير", "Numbers over time", "الأرقام مع الوقت", Chart),
        ]),
        new("people", "People", "الأشخاص", People,
        [
            new("UsersManagement", "Users", "المستخدمون", "Parents and specialists", "الأهل والأخصائيون", People, "UserAccount", "UserFamily", "InviteReview"),
            new("SpecialistsManagement", "Specialists", "الأخصائيون", "The approved team", "الفريق المعتمد", Badge, "SpecialistRecord"),
            new("SpecialistApprovals", "Approvals", "طلبات الاعتماد", "New applications", "طلبات الانضمام", Shield),
        ]),
        new("operations", "Operations", "العمليات", Calendar,
        [
            new("BookingsManagement", "Bookings", "المواعيد", "Every session", "كل الجلسات", Check, "BookingRecord"),
            new("BillingManagement", "Finance", "المالية", "Payments and transfers", "الدفعات والتحويلات", Wallet),
            new("TeamMessages", "Specialist messages", "رسائل الأخصائيين", "Talk with your specialists", "تواصل مع الأخصائيين", Message),
            new("SupportRequests", "Support", "الدعم", "Questions to answer", "أسئلة تنتظر ردًا", Help),
            new("Comments", "Comments", "التعليقات", "What families write under posts", "ما تكتبه العائلات تحت المنشورات", Message),
        ]),
        new("platform", "Platform", "المنصة", Layers,
        [
            new("ContentManagement", "Content", "المحتوى", "Skills, play and vaccines", "المهارات واللعب والمطاعيم", Book, "ContentForm"),
            new("AiGovernance", "Assistant rules", "قواعد المساعد", "What Rafiq may say", "ما يقوله رفيق", Spark),
            new("Appearance", "Appearance", "المظهر", "Colours of the site", "ألوان الموقع", Palette),
        ]),
    ];

    public static StaffArea[] For(string role) => role == AppRoles.Admin ? Admin : Specialist;
    public static string SettingsPage(string role) => role == AppRoles.Admin ? "AdminSettings" : "SpecialistSettings";

    // Icon drawings (24 x 24, lines only).
    public const string Home = "M4 11l8-7 8 7v8a1 1 0 0 1-1 1h-4v-6H9v6H5a1 1 0 0 1-1-1z";
    public const string Calendar = "M5 5h14a1 1 0 0 1 1 1v13a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1zM8 3v4M16 3v4M4 10h16";
    public const string Check = "M5 5h14a1 1 0 0 1 1 1v13a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1zM8 3v4M16 3v4M9 14l2 2 4-4";
    public const string History = "M4 12a8 8 0 1 0 2.500-5.800M4 4v4h4M12 8v4l3 2";
    public const string People = "M9 11a3.500 3.500 0 1 0 0-7 3.500 3.500 0 0 0 0 7zM2.500 20a6.500 6.500 0 0 1 13 0M16 4.500a3.500 3.500 0 0 1 0 6.500M18 14.500a6.500 6.500 0 0 1 3.500 5.500";
    public const string Message = "M5 5h14a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1h-8l-5 4v-4H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1zM8 9h8M8 12h5";
    public const string Heart = "M12 20S4 15 4 9.500A4.300 4.300 0 0 1 12 7a4.300 4.300 0 0 1 8 2.500C20 15 12 20 12 20z";
    public const string Badge = "M6 3h12a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1zM12 12a2.500 2.500 0 1 0 0-5 2.500 2.500 0 0 0 0 5zM8 17a4 4 0 0 1 8 0";
    public const string Picture = "M5 4h14a1 1 0 0 1 1 1v14a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1zM8.500 10a1.500 1.500 0 1 0 0-3 1.500 1.500 0 0 0 0 3zM4 17l5-5 4 4 3-3 4 4";
    public const string Clock = "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM12 7v5l3 2";
    public const string Wallet = "M5 6h13a1 1 0 0 1 1 1v2M5 6a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h14a1 1 0 0 0 1-1V10a1 1 0 0 0-1-1H5M16 14.500h.01M5 6l9-3v3";
    public const string Chart = "M4 4v16h16M8 16v-4M12 16V8M16 16v-6";
    public const string Shield = "M12 3l7 3v5c0 5-3.500 8-7 10-3.500-2-7-5-7-10V6zM9 12l2 2 4-4";
    public const string Help = "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM9.500 9.500a2.500 2.500 0 1 1 3.500 2.300c-.700.300-1 .800-1 1.700M12 16.500h.01";
    public const string Layers = "M12 3l9 5-9 5-9-5zM3 12l9 5 9-5M3 16l9 5 9-5";
    public const string Book = "M4 5a2 2 0 0 1 2-2h13v15H6a2 2 0 0 0-2 2zM4 20a1.500 1.500 0 0 0 2 1h13v-3M8 7h7M8 11h5";
    public const string Spark = "M12 4l1.800 5.200L19 11l-5.200 1.800L12 18l-1.800-5.200L5 11l5.200-1.800zM19 4v3M17.500 5.500h3M5 17v3M3.500 18.500h3";
    public const string Palette = "M12 3a9 9 0 1 0 0 18c1.500 0 2-1 1.500-2-.700-1.500.300-3 2-3H18a3 3 0 0 0 3-3c0-5.500-4-10-9-10zM7.500 11h.01M10.500 7h.01M15 7.500h.01";
    public const string Settings = "M4 7h9M17 7h3M4 17h3M11 17h9M15 9a2 2 0 1 0 0-4 2 2 0 0 0 0 4zM9 19a2 2 0 1 0 0-4 2 2 0 0 0 0 4z";
    public const string Leave = "M10 4H6a1 1 0 0 0-1 1v14a1 1 0 0 0 1 1h4M15 8l4 4-4 4M9 12h10";
    public const string Person = "M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM4 20a8 8 0 0 1 16 0";
}
