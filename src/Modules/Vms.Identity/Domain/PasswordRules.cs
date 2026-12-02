using System.Text;

namespace Vms.Identity.Domain;

public static class PasswordRules
{
    public const int Minimum = 12;
    public const int Maximum = 128;

    // Long passwords people often choose. A larger list can replace this one later.
    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "passwordpassword", "password1234", "password12345", "password123456", "password@123", "password@1234", "passw0rd1234", "p@ssword1234", "p@ssw0rd1234", "welcome12345",
        "welcome@1234", "welcome@12345", "letmein12345", "letmeinletmein", "qwertyuiop12", "qwertyuiop123", "qwertyuiopasdf", "qwerty123456", "qwerty12345678", "iloveyou1234",
        "administrator", "administrator1", "admin1234567", "admin@123456", "changeme1234", "changemenow1", "correcthorsebatterystaple", "trustno1trustno1", "india@123456", "company12345",
        "football1234", "baseball1234", "superman1234", "sunshine1234", "princess1234", "monkey123456", "dragon123456", "master123456", "abc123abc123", "abcd1234abcd", "abcd12345678",
        "1q2w3e4r5t6y", "1qaz2wsx3edc", "zaq12wsxcde3", "asdfghjkl123", "zxcvbnm12345", "vendor123456", "freelancer12", "freelancer123",
    };

    /// <summary>Spaces and any letters are fine. The same text typed on different keyboards counts as the same.</summary>
    public static string Normalize(string password) => (password ?? string.Empty).Normalize(NormalizationForm.FormKC);

    /// <summary>Gives a code for the first problem, or null.</summary>
    public static string? Problem(string password, string email)
    {
        var p = Normalize(password);
        if (p.Length < Minimum)
        {
            return "too-short";
        }

        if (p.Length > Maximum)
        {
            return "too-long";
        }

        var name = (email ?? string.Empty).Split('@')[0];
        if (Common.Contains(p) || p.Distinct().Count() < 5 || IsSequence(p))
        {
            return "too-common";
        }

        return name.Length >= 4 && p.Contains(name, StringComparison.OrdinalIgnoreCase) ? "contains-email" : null;
    }

    private static bool IsSequence(string p)
    {
        for (var step = -1; step <= 1; step++)
        {
            if (p.Zip(p.Skip(1)).All(x => x.Second - x.First == step))
            {
                return true;
            }
        }

        return false;
    }
}
