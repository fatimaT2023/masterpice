using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
    {
        // Accounts are usable right after sign-up; the address is not confirmed first.
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;

        // Same rules as the register page: 8+ characters, an uppercase letter and a number.
        options.Password.RequiredLength = 8;
        options.Password.RequireUppercase = true;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = false;
        options.Password.RequireNonAlphanumeric = false;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.LogoutPath = "/Account/Logout";
    options.SlidingExpiration = true;
});

// When an admin deactivates an account (its security stamp changes), open sessions end within a minute.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.FromMinutes(1));

// Password reset links work for one hour.
builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));

// E-mails (password reset, caregiver invitations, confirmed appointments): one queue for the whole site.
builder.Services.AddSingleton<MasterpieceMVC.Services.EmailService>();
builder.Services.AddHostedService(s => s.GetRequiredService<MasterpieceMVC.Services.EmailService>());

builder.Services.AddScoped<MasterpieceMVC.Services.FamilyService>();
builder.Services.AddScoped<MasterpieceMVC.Services.ParentPageData>();
builder.Services.AddScoped<MasterpieceMVC.Services.SpecialistDirectory>();
builder.Services.AddScoped<MasterpieceMVC.Services.BookingService>();
builder.Services.AddScoped<MasterpieceMVC.Services.ReportService>();
builder.Services.AddScoped<MasterpieceMVC.Services.ChildRecordService>();
builder.Services.AddScoped<MasterpieceMVC.Services.SpecialistPageData>();
builder.Services.AddScoped<MasterpieceMVC.Services.SpecialistDayService>();
builder.Services.AddScoped<MasterpieceMVC.Services.SpecialistCalendarService>();
builder.Services.AddScoped<MasterpieceMVC.Services.SpecialistFamilyService>();
builder.Services.AddScoped<MasterpieceMVC.Services.SpecialistPracticeService>();
builder.Services.AddScoped<MasterpieceMVC.Services.SpecialistPostService>();
builder.Services.AddScoped<MasterpieceMVC.Services.SpecialistLookService>();
builder.Services.AddScoped<MasterpieceMVC.Services.PostTalkService>();
builder.Services.AddScoped<MasterpieceMVC.Services.OwnAccountService>();
builder.Services.AddScoped<MasterpieceMVC.Services.AdminPeopleService>();
builder.Services.AddScoped<MasterpieceMVC.Services.AdminDeskService>();
builder.Services.AddScoped<MasterpieceMVC.Services.AdminPlatformService>();
builder.Services.AddScoped<MasterpieceMVC.Services.NotificationService>();
builder.Services.AddScoped<MasterpieceMVC.Services.MessagingService>();
builder.Services.AddScoped<MasterpieceMVC.Services.AiAssistantService>();
builder.Services.AddScoped<MasterpieceMVC.Services.SupportService>();
builder.Services.AddScoped<MasterpieceMVC.Services.AdminContentService>();
builder.Services.AddScoped<MasterpieceMVC.Services.ContentLibraryService>();
builder.Services.AddScoped<MasterpieceMVC.Services.CheckoutService>();
// Specialists are paid once a month: PayoutClock makes the statements and follows the transfers.
builder.Services.AddScoped<MasterpieceMVC.Services.PayoutService>();
builder.Services.AddScoped<MasterpieceMVC.Services.TeamTalkService>();
builder.Services.AddScoped<MasterpieceMVC.Services.SpecialistNewsService>();
builder.Services.AddHostedService<MasterpieceMVC.Services.PayoutClock>();
builder.Services.AddScoped<MasterpieceMVC.Services.AiToolsService>();
builder.Services.AddScoped<MasterpieceMVC.Services.ConcernCoachService>();
builder.Services.AddScoped<MasterpieceMVC.Services.NoteAdviceService>();
builder.Services.AddScoped<MasterpieceMVC.Services.ParentActionsService>();
builder.Services.AddScoped<MasterpieceMVC.Services.StaffAssistantService>();
builder.Services.AddMemoryCache();
// Payments go to the JoPACC (CliQ) sandbox: no real money moves. Address and paths are in JoPacc in appsettings.json.
builder.Services.AddHttpClient<MasterpieceMVC.Services.JoPaccService>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["JoPacc:BaseUrl"] ?? throw new InvalidOperationException("JoPacc:BaseUrl is missing."));
    client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("JoPacc:TimeoutSeconds", 20));
});
// PayPal's sandbox, the second way to pay. The keys are PayPal:ClientId and PayPal:Secret in the user secrets.
builder.Services.AddHttpClient<MasterpieceMVC.Services.PayPalService>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["PayPal:BaseUrl"] ?? throw new InvalidOperationException("PayPal:BaseUrl is missing."));
    client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("PayPal:TimeoutSeconds", 20));
});
// AI answers come from Groq when a key is set, otherwise from Ollama on this machine (AiModelClient sets the time limits).
builder.Services.AddScoped<MasterpieceMVC.Services.AiModelClient>();
builder.Services.AddHttpClient("ai", client => client.Timeout = Timeout.InfiniteTimeSpan);

builder.Services.AddControllersWithViews(options =>
    // Every POST form must carry the anti-forgery token.
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));

var app = builder.Build();

await DbSeeder.SeedAsync(app.Services);
using (var scope = app.Services.CreateScope())
    await MasterpieceMVC.Services.SiteColours.LoadAsync(scope.ServiceProvider.GetRequiredService<MasterpieceMVC.Data.ApplicationDbContext>());

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
// In dark mode the style files are sent with their dark colours, and always in the colours of the site (Services/DarkCss.cs).
MasterpieceMVC.Services.DarkCss.UseDarkCss(app);
// Without this header browsers guess how long to keep a script or style, and go on showing the old one after an update.
// "no-cache" keeps the copy but asks each time (a 304 when nothing changed); addresses with ?v= change by themselves.
// Style files always ask: the administrator can change the colours of the site (Services/SiteColours.cs).
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = c => c.Context.Response.Headers.CacheControl =
        c.Context.Request.Query.ContainsKey("v") && !c.File.Name.EndsWith(".css") ? "public,max-age=31536000,immutable" : "no-cache"
});
// Browsers that visited before the header above still hold old scripts and styles: the first page they open now
// tells them, once, to drop those copies. Sign-in and saved data are not touched.
app.Use(async (context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method) && context.Request.Headers.Accept.ToString().Contains("text/html")
        && !context.Request.Cookies.ContainsKey("rafiqFreshFiles2"))
    {
        context.Response.Headers["Clear-Site-Data"] = "\"cache\"";
        context.Response.Cookies.Append("rafiqFreshFiles2", "1", new CookieOptions
        { MaxAge = TimeSpan.FromDays(365), HttpOnly = true, Secure = context.Request.IsHttps, SameSite = SameSiteMode.Lax });
    }
    await next();
});
// An old address (/parent/bookings.html) goes to the page's own one (/Parent/Bookings).
app.Use(async (context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method) && MasterpieceMVC.Services.PageLinks.FromOldPath(context.Request.Path) is { } page)
    {
        context.Response.Redirect(page + context.Request.QueryString, permanent: true);
        return;
    }
    await next();
});
app.UseRouting();
// One address per page: "/", "/parent/bookings" and "/Parent/Bookings/" all end at the full /Controller/Action. The page scripts
// read the page's name from the address, and its links are written from there.
app.Use(async (context, next) =>
{
    var action = context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>();
    if (HttpMethods.IsGet(context.Request.Method) && action is { AttributeRouteInfo: null })
    {
        var address = "/" + action.ControllerName + "/" + action.ActionName;
        if (!string.Equals(context.Request.Path.Value, address, StringComparison.Ordinal))
        {
            context.Response.Redirect(address + context.Request.QueryString);
            return;
        }
    }
    await next();
});

app.UseAuthentication();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}")   // an id goes after "?", so the address stays /Controller/Action
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
