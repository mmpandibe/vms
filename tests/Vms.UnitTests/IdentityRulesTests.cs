using System.Text;
using Vms.Identity.Domain;
using Xunit;

namespace Vms.UnitTests;

public class IdentityRulesTests
{
    private static readonly byte[] RfcSecret = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory]
    [InlineData(59, "94287082")]
    [InlineData(1111111109, "07081804")]
    [InlineData(1111111111, "14050471")]
    [InlineData(1234567890, "89005924")]
    [InlineData(2000000000, "69279037")]
    public void App_codes_match_the_published_test_values(long seconds, string expected) =>
        Assert.Equal(expected, Totp.Code(RfcSecret, seconds / 30, 8));

    [Fact]
    public void A_code_works_one_step_early_or_late_and_only_once()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var step = Totp.Step(now);
        foreach (var s in new[] { step - 1, step, step + 1 })
        {
            Assert.Equal(s, Totp.Match(RfcSecret, Totp.Code(RfcSecret, s), now, null));
        }

        Assert.Null(Totp.Match(RfcSecret, Totp.Code(RfcSecret, step - 2), now, null));
        Assert.Null(Totp.Match(RfcSecret, Totp.Code(RfcSecret, step + 2), now, null));
        Assert.Null(Totp.Match(RfcSecret, Totp.Code(RfcSecret, step), now, step));
        Assert.Null(Totp.Match(RfcSecret, Totp.Code(RfcSecret, step - 1), now, step));
        Assert.Null(Totp.Match(RfcSecret, string.Empty, now, null));
        Assert.Equal(step, Totp.Match(RfcSecret, Totp.Code(RfcSecret, step).Insert(3, " "), now, null));
    }

    [Fact]
    public void Base32_matches_the_published_test_values()
    {
        Assert.Equal("MZXW6YTBOI", Totp.Base32(Encoding.ASCII.GetBytes("foobar")));
        Assert.Equal("MZXW6", Totp.Base32(Encoding.ASCII.GetBytes("foo")));
    }

    [Theory]
    [InlineData("short", "too-short")]
    [InlineData("password12345", "too-common")]
    [InlineData("aaaaaaaaaaaaaaaa", "too-common")]
    [InlineData("abcdefghijklmnop", "too-common")]
    [InlineData("9876543210987654", null)]
    [InlineData("river stone lamp seven", null)]
    [InlineData("ravi.sample-2026-x", "contains-email")]
    [InlineData("மழை நதி விளக்கு ஏழு", null)]
    public void Passwords_follow_the_rules(string password, string? problem) =>
        Assert.Equal(problem, PasswordRules.Problem(password, "ravi.sample@example.test"));

    [Fact]
    public void A_very_long_password_is_refused() => Assert.Equal("too-long", PasswordRules.Problem(new string('x', 129), "a@b.test"));

    [Fact]
    public void Waiting_times_grow_to_one_hour()
    {
        Assert.Null(Lockout.WaitAfter(4));
        Assert.Equal(1, Lockout.WaitAfter(5)!.Value.TotalMinutes);
        Assert.Equal(2, Lockout.WaitAfter(6)!.Value.TotalMinutes);
        Assert.Equal(60, Lockout.WaitAfter(500)!.Value.TotalMinutes);
    }
}
