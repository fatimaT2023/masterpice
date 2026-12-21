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
        // No e-mail service in this project, so accounts are usable right after sign-up.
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
    options.LoginPath = "/public/login.html";
    options.AccessDeniedPath = "/account/access-denied";
    options.LogoutPath = "/account/logout";
    options.SlidingExpiration = true;
});

// When an admin deactivates an account (its security stamp changes), open sessions end within a minute.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.AddScoped<MasterpieceMVC.Services.FamilyService>();
builder.Services.AddScoped<MasterpieceMVC.Services.ParentPageData>();
builder.Services.AddScoped<MasterpieceMVC.Services.SpecialistDirectory>();
builder.Services.AddScoped<MasterpieceMVC.Services.BookingService>();
builder.Services.AddScoped<MasterpieceMVC.Services.ReportService>();
builder.Services.AddScoped<MasterpieceMVC.Services.ChildRecordService>();
builder.Services.AddScoped<MasterpieceMVC.Services.SpecialistPageData>();
builder.Services.AddScoped<MasterpieceMVC.Services.AdminPageData>();
builder.Services.AddScoped<MasterpieceMVC.Services.NotificationService>();
builder.Services.AddScoped<MasterpieceMVC.Services.MessagingService>();
builder.Services.AddScoped<MasterpieceMVC.Services.AiAssistantService>();
builder.Services.AddScoped<MasterpieceMVC.Services.SupportService>();
builder.Services.AddScoped<MasterpieceMVC.Services.AdminContentService>();
builder.Services.AddScoped<MasterpieceMVC.Services.CheckoutService>();
builder.Services.AddScoped<MasterpieceMVC.Services.AiToolsService>();
builder.Services.AddMemoryCache();
// Payments go to the JoPACC (CliQ) sandbox: no real money moves. Address and paths are in JoPacc in appsettings.json.
builder.Services.AddHttpClient<MasterpieceMVC.Services.JoPaccService>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["JoPacc:BaseUrl"] ?? throw new InvalidOperationException("JoPacc:BaseUrl is missing."));
    client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("JoPacc:TimeoutSeconds", 20));
});
// The assistant asks the Ollama server on this machine; models are tried in the order of Ai:Models.
builder.Services.AddHttpClient("ollama", client => client.Timeout = Timeout.InfiniteTimeSpan);

builder.Services.AddControllersWithViews(options =>
    // Every POST form must carry the anti-forgery token.
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));

var app = builder.Build();

await DbSeeder.SeedAsync(app.Services);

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
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
