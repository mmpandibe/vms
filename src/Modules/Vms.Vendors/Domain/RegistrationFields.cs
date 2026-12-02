using System.Globalization;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace Vms.Vendors.Domain;

/// <summary>A field is asked only when another field has one of these values.</summary>
public sealed record FieldCondition(string Field, IReadOnlyList<string> Values);

/// <summary>A field of the registration form. Kind: text, long, number, email, phone, url, date, select, multi or check.</summary>
public sealed record RegistrationField(string Name, string Section, string Kind, int MaxLength, bool IsRequired, string? List = null, FieldCondition? When = null);

public static partial class RegistrationFields
{
    private static readonly RegistrationField[] Work =
    [
        new("experienceYears", "work", "number", 4, true),
        new("services", "work", "multi", 300, true, "services"),
        new("servicesOther", "work", "text", 200, true, When: new("services", ["OTHER"])),
        new("platforms", "work", "multi", 300, true, "platforms"),
        new("platformsOther", "work", "text", 200, true, When: new("platforms", ["OTHER"])),
        new("languages", "work", "text", 200, true, When: new("services", ["CE", "ATW", "ATR", "IDX"])),
        new("specializations", "work", "multi", 400, true, "specializations"),
        new("specializationsOther", "work", "text", 200, true, When: new("specializations", ["OTHER"])),
        new("styleManuals", "work", "multi", 100, false, "styleManuals", new("services", ["CE"])),
        new("styleManualsOther", "work", "text", 200, true, When: new("styleManuals", ["OTHER"])),
    ];

    private static readonly RegistrationField[] Individual =
    [
        new("firstName", "person", "text", 60, true), new("middleName", "person", "text", 60, false), new("lastName", "person", "text", 60, true),
        new("gender", "person", "select", 10, false, "genders"), new("genderSelf", "person", "text", 60, false, When: new("gender", ["SELF"])),
        new("birthDate", "person", "date", 10, false), new("adult", "person", "check", 3, true),
        new("mobile", "contact", "phone", 30, true), new("alternateEmail", "contact", "email", 254, false), new("street", "contact", "long", 300, true),
        new("city", "contact", "text", 80, false), new("state", "contact", "text", 80, false), new("pinCode", "contact", "text", 20, true),
        .. Work,
        new("workType", "work", "select", 10, true, "workTypes"),
        new("education", "more", "long", 500, false), new("summary", "more", "long", 1000, false), new("additionalInfo", "more", "long", 1000, false),
    ];

    private static readonly RegistrationField[] Company =
    [
        new("companyName", "company", "text", 100, true), new("website", "company", "url", 200, false), new("street", "company", "long", 300, true),
        new("city", "company", "text", 80, true), new("state", "company", "text", 80, false), new("pinCode", "company", "text", 20, false),
        new("primaryName", "people", "text", 120, true), new("primaryEmail", "people", "email", 254, true), new("primaryMobile", "people", "phone", 30, true),
        new("secondaryName", "people", "text", 120, true), new("secondaryEmail", "people", "email", 254, true), new("secondaryMobile", "people", "phone", 30, true),
        .. Work,
        new("summary", "more", "long", 1000, false), new("additionalInfo", "more", "long", 1000, false),
    ];

    public static IReadOnlyList<RegistrationField> For(string kind) => kind == "company" ? Company : Individual;

    /// <summary>False when the field is not asked because of another answer.</summary>
    public static bool IsAsked(RegistrationField field, Func<string, string> valueOf)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(valueOf);
        return field.When is not { } w || Parts(valueOf(w.Field)).Any(w.Values.Contains);
    }

    /// <summary>Null when the value is fine, otherwise a problem code. Empty values are fine while the form is not complete.</summary>
    public static string? Problem(RegistrationField field, string value, Func<string, IReadOnlyCollection<string>> codes, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(codes);
        if (value.Length == 0)
        {
            return null;
        }

        if (value.Length > field.MaxLength || value.Any(c => char.IsControl(c) && c is not '\n' and not '\r'))
        {
            return "too-long-text";
        }

        return field.Kind switch
        {
            "multi" => Parts(value).All(codes(field.List!).Contains) ? null : "choose",
            "select" => codes(field.List!).Contains(value) ? null : "choose",
            "check" => value == "yes" ? null : "choose",
            "number" => decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 70 ? null : "years",
            "phone" => Phone().IsMatch(value) && value.Count(char.IsAsciiDigit) is >= 6 and <= 15 ? null : "mobile",
            "email" => MailAddress.TryCreate(value, out var m) && m.Address == value && m.Host.Contains('.', StringComparison.Ordinal) ? null : "format",
            "url" => Uri.TryCreate(value, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http") ? null : "website",
            "date" => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d > today.AddYears(-18) ? "adult" : d < today.AddYears(-110) ? "date" : null : "date",
            _ => null,
        };
    }

    public static IEnumerable<string> Parts(string value) => value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    [GeneratedRegex(@"^\+?[0-9][0-9 ()-]{5,28}$")]
    private static partial Regex Phone();
}
