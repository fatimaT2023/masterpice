using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Please enter your email.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Remember me")]
    public bool Remember { get; set; }

    // Where to go after a successful login (only local URLs are accepted).
    public string? ReturnUrl { get; set; }
}
