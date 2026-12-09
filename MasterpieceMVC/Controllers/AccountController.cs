using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

// Sign-up, sign-in and sign-out with ASP.NET Core Identity.
// The page URLs stay the same as the original site (/public/login.html, /public/register.html).
public class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ILogger<AccountController> logger) : Controller
{
    private const string LoginView = "~/Views/Public/Login.cshtml";
    private const string RegisterView = "~/Views/Public/Register.cshtml";

    // ---------- Login ----------

    [HttpGet("/public/login.html")]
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

    [HttpPost("/public/login.html")]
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

    [HttpGet("/public/register.html")]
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

    [HttpPost("/public/register.html")]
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

        if (identityRole == AppRoles.Parent && !string.IsNullOrWhiteSpace(model.Invite))
            return Redirect("/public/caregiver-invitation.html?invite=" + Uri.EscapeDataString(model.Invite));

        return identityRole == AppRoles.Specialist
            ? RedirectToAction("SpecialistOnboarding", "Specialist")
            : RedirectToAction("Onboarding", "Parent");
    }

    // ---------- Logout ----------

    [HttpPost("/account/logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    // ---------- Access denied ----------

    [HttpGet("/account/access-denied")]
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
