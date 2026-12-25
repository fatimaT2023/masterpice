using System.Text.RegularExpressions;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services;

/// <summary>What people of the staff change in their own account: name, phone number and password.</summary>
public partial class OwnAccountService(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, IMemoryCache cache)
{
    public record Result(bool Ok, string English, string Arabic);

    [GeneratedRegex(@"^\+?[0-9][0-9 ()-]{6,24}$")] private static partial Regex Phone();

    public async Task<Result> SaveAsync(ApplicationUser me, string? name, string? phone)
    {
        name = string.Join(' ', (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        phone = (phone ?? "").Trim();
        if (name.Length is < 2 or > 80) return new(false, "Enter your name (2 to 80 letters).", "اكتب اسمك (من حرفين إلى 80 حرفًا).");
        if (phone != "" && !Phone().IsMatch(phone)) return new(false, "Enter a phone number, for example +962 79 000 0000.", "أدخل رقم هاتف، مثل ‎+962 79 000 0000.");
        me.FullName = name;
        me.PhoneNumber = phone == "" ? null : phone;
        await users.UpdateAsync(me);
        return new(true, "Your account is saved.", "حُفظ حسابك.");
    }

    /// <summary>Five wrong passwords, then a break of 15 minutes. Other open sessions end; this one stays.</summary>
    public async Task<Result> ChangePasswordAsync(ApplicationUser me, string? current, string? password, string? again)
    {
        var key = "password-tries:" + me.Id;
        var tries = cache.Get<int>(key);
        if (tries >= 5) return new(false, "Too many tries. Wait 15 minutes, then try again.", "محاولات كثيرة. انتظر 15 دقيقة ثم حاول من جديد.");
        if (string.IsNullOrEmpty(password) || password != again) return new(false, "The two new passwords are not the same.", "كلمتا السر الجديدتان غير متطابقتين.");
        var result = await users.ChangePasswordAsync(me, current ?? "", password);
        if (result.Succeeded)
        {
            cache.Remove(key);
            await signIn.RefreshSignInAsync(me);
            return new(true, "Your password is changed.", "تغيّرت كلمة السر.");
        }
        if (result.Errors.All(e => e.Code != nameof(IdentityErrorDescriber.PasswordMismatch)))
            return new(false, "Use at least 8 characters, with a capital letter and a number.", "استخدم 8 أحرف على الأقل، منها حرف إنجليزي كبير ورقم.");
        cache.Set(key, tries + 1, TimeSpan.FromMinutes(15));
        return new(false, "Your current password is not right.", "كلمة السر الحالية غير صحيحة.");
    }
}
