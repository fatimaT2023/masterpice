namespace MasterpieceMVC.Models;

public static class AppRoles
{
    public const string Parent = "Parent";
    public const string Specialist = "Specialist";
    public const string Admin = "Admin";

    public static readonly string[] All = [Parent, Specialist, Admin];

    // Maps the lowercase role used by the front end ("parent") to the Identity role name ("Parent").
    public static string? FromClient(string? role) => role?.ToLowerInvariant() switch
    {
        "parent" => Parent,
        "specialist" => Specialist,
        _ => null
    };
}
