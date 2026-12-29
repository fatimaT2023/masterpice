using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels;
using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using System.Text;

namespace MasterpieceMVC.Controllers;

// Sign-up, sign-in and sign-out with ASP.NET Core Identity.
// The pages open at /Account/Login, /Account/Register and /Account/ForgotPassword.
public class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    EmailService email,
    IMemoryCache cache,
    ILogger<AccountController> logger) : Controller
{
    private const string LoginView = "~/Views/Public/Login.cshtml";
    private const string RegisterView = "~/Views/Public/Register.cshtml";

    // ---------- Login ----------

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        // Already signed in: go straight to the right workspace.
        if (User.Identity?.IsAuthenticated == true)
        {
            var current = await userManager.GetUserAsync(User);
            if (current != null && current.Status != "inactive")
                return await RedirectByRoleAsync(current, returnUrl);
            await signInManager.SignOutAsync();
        }
        return View(LoginView, new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(LoginView, model);

        var user = await userManager.FindByEmailAsync(model.Email.Trim());
        if (user == null)
        {
            ModelState.AddModelError(nameof(model.Email), "No account was found for this email. Please register first.");
            return View(LoginView, model);
        }

        if (user.Status == "inactive")
        {
            ModelState.AddModelError(string.Empty, "This account is deactivated. Contact support.");
            return View(LoginView, model);
        }

        var result = await signInManager.PasswordSignInAsync(user, model.Password, model.Remember, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Too many failed attempts. Try again in a few minutes.");
            return View(LoginView, model);
        }
        if (!result.Succeeded)
        {
            ModelState.AddModelError(nameof(model.Password), "Incorrect password. Please try again.");
            return View(LoginView, model);
        }

        logger.LogInformation("User {Email} signed in.", user.Email);
        return await RedirectByRoleAsync(user, model.ReturnUrl);
    }

    // ---------- Register ----------

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register(string? role = null, string? invite = null)
    {
        var model = new RegisterViewModel
        {
            Role = role == "specialist" ? "specialist" : "parent",
            Invite = invite
        };
        return View(RegisterView, model);
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        var identityRole = AppRoles.FromClient(model.Role);
        if (identityRole == null)
            ModelState.AddModelError(nameof(model.Role), "Choose Parent or Specialist.");

        if (!ModelState.IsValid)
            return View(RegisterView, model);

        var email = model.Email.Trim().ToLowerInvariant();
        if (await userManager.FindByEmailAsync(email) != null)
        {
            ModelState.AddModelError(nameof(model.Email), "This email is already registered. Log in, or use another email.");
            return View(RegisterView, model);
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            PhoneNumber = model.Phone.Trim(),
            Status = "active",
            CreatedAt = DateTime.UtcNow
        };

        var created = await userManager.CreateAsync(user, model.Password);
        if (!created.Succeeded)
        {
            foreach (var error in created.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(RegisterView, model);
        }

        await userManager.AddToRoleAsync(user, identityRole!);
        await signInManager.SignInAsync(user, isPersistent: false);
        logger.LogInformation("New {Role} account {Email} created.", identityRole, email);
        SendWelcome(user, identityRole!);

        if (identityRole == AppRoles.Parent && !string.IsNullOrWhiteSpace(model.Invite))
            return Redirect("/Public/CaregiverInvitation?invite=" + Uri.EscapeDataString(model.Invite));

        return identityRole == AppRoles.Specialist
            ? RedirectToAction("SpecialistOnboarding", "Specialist")
            : RedirectToAction("Onboarding", "Parent");
    }

    // One welcome message for a new account. It waits in the e-mail queue, so sign-up never waits for it or fails because of it.
    private void SendWelcome(ApplicationUser user, string role)
    {
        // Anyone can type any address here, so only a plain first name goes into the message, never a link or free text.
        var first = user.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        var plain = first.Length is > 0 and <= 30 && first.All(c => char.IsLetter(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark);
        string ar = plain ? $"أهلاً {first}! " : "أهلاً وسهلاً! ", en = plain ? $"Hi {first}! " : "Hello! ";
        const string subject = "أهلاً بكم في رفيق · Welcome to RAFIQ";

        if (role == AppRoles.Specialist)
            email.Queue(user.Email, subject,
                ar + "حسابكم كمختص في رفيق صار جاهز. الخطوة الجاية: عبّوا بيانات عملكم وأرسلوها، وفريق رفيق بيراجعها قبل ما يظهر ملفكم للأهل.",
                en + "Your RAFIQ specialist account is ready. Next step: fill in your professional details and send them. The RAFIQ team reviews them before families can see your profile.",
                "أكملوا ملفكم", "Complete your profile", "/Specialist/SpecialistOnboarding",
                new Words("If you did not sign up, ignore this message.", "إذا مش إنتو اللي سجلتوا، تجاهلوا هاي الرسالة."), true);
        else
            email.Queue(user.Email, subject,
                ar + "حسابكم في رفيق صار جاهز. هون بتلاقوا أنشطة تناسب عمر طفلكم، وبتتابعوا نموه، وبتحجزوا مع مختصين.",
                en + "Your RAFIQ account is ready. Find activities that fit your child's age, follow their growth and book specialists.",
                "افتحوا رفيق", "Open RAFIQ", "/Parent/ParentDashboard",
                new Words("If you did not sign up, ignore this message.", "إذا مش إنتو اللي سجلتوا، تجاهلوا هاي الرسالة."), true);
    }

    // ---------- Forgotten password ----------

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPassword() => View("~/Views/Public/ForgotPassword.cshtml");

    // The answer is the same whether the account exists or not.
    [HttpPost, ActionName("ForgotPassword")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendResetLink([FromForm] string? address)
    {
        address = (address ?? "").Trim().ToLowerInvariant();
        if (address.Length > 256 || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(address)) return BadRequest();
        if (!email.Ready) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        // One link a minute for an address, and 20 an hour from one computer.
        if (TooMany("reset:" + address, 1, TimeSpan.FromMinutes(1)) ||
            TooMany("reset-ip:" + HttpContext.Connection.RemoteIpAddress, 20, TimeSpan.FromHours(1)))
            return StatusCode(StatusCodes.Status429TooManyRequests);

        var user = await userManager.FindByEmailAsync(address);
        if (user != null && user.Status != "inactive")
        {
            var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await userManager.GeneratePasswordResetTokenAsync(user)));
            email.Queue(user.Email, "إعادة تعيين كلمة السر · Reset your RAFIQ password",
                "وصلنا طلب لتغيير كلمة سر حسابكم في رفيق. الرابط بيشتغل مرة وحدة ولمدة ساعة.",
                "We received a request to change your RAFIQ password. The link works once, for one hour.",
                "تغيير كلمة السر", "Reset password", $"/Account/ForgotPassword?uid={Uri.EscapeDataString(user.Id)}&token={token}",
                new Words("If you did not ask for it, ignore this message and your password stays the same.", "إذا ما طلبتوا هاد، تجاهلوا الرسالة وكلمة السر بتضل زي ما هي."));
        }
        return Ok();
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword([FromForm] string? uid, [FromForm] string? token, [FromForm] string? password)
    {
        string plain;
        try { plain = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token ?? "")); }
        catch (FormatException) { return BadRequest("link"); }
        var user = string.IsNullOrEmpty(uid) ? null : await userManager.FindByIdAsync(uid);
        if (user == null || user.Status == "inactive" || plain.Length == 0) return BadRequest("link");

        // Also changes the security stamp: the link cannot be used again and other open sessions end.
        var result = await userManager.ResetPasswordAsync(user, plain, password ?? "");
        if (!result.Succeeded)
            return BadRequest(result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)) ? "link" : "password");
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        logger.LogInformation("Password of user {Id} was reset by e-mail link.", user.Id);
        return Ok();
    }

    private bool TooMany(string key, int max, TimeSpan window)
    {
        var used = cache.GetOrCreate(key, e => { e.AbsoluteExpirationRelativeToNow = window; return new Counter(); })!;
        return Interlocked.Increment(ref used.Value) > max;
    }
    private sealed class Counter { public int Value; }

    // ---------- Logout ----------

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    // ---------- Access denied ----------

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> AccessDenied()
    {
        // A signed-in user opened a page of another role: send them back to their own workspace.
        var user = await userManager.GetUserAsync(User);
        if (user == null) return RedirectToAction(nameof(Login));
        return await RedirectByRoleAsync(user, null);
    }

    private async Task<IActionResult> RedirectByRoleAsync(ApplicationUser user, string? returnUrl)
    {
        var roles = await userManager.GetRolesAsync(user);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) && ReturnUrlFitsRole(returnUrl, roles))
            return LocalRedirect(returnUrl);

        if (roles.Contains(AppRoles.Admin)) return RedirectToAction("AdminDashboard", "Admin");
        if (roles.Contains(AppRoles.Specialist)) return RedirectToAction("SpecialistDashboard", "Specialist");
        return RedirectToAction("ParentDashboard", "Parent");
    }

    private static bool ReturnUrlFitsRole(string url, IList<string> roles)
    {
        if (url.StartsWith("/admin/", StringComparison.OrdinalIgnoreCase)) return roles.Contains(AppRoles.Admin);
        if (url.StartsWith("/specialist/", StringComparison.OrdinalIgnoreCase)) return roles.Contains(AppRoles.Specialist);
        if (url.StartsWith("/parent/", StringComparison.OrdinalIgnoreCase)) return roles.Contains(AppRoles.Parent);
        return true;
    }
}
