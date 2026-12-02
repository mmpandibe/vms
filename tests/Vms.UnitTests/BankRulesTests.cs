using Vms.Vendors.Domain;
using Xunit;

namespace Vms.UnitTests;

public sealed class BankRulesTests
{
    [Theory]
    [InlineData("GB82WEST12345698765432", true)]
    [InlineData("DE89370400440532013000", true)]
    [InlineData("DE89370400440532013001", false)]
    [InlineData("DE8937040044", false)]
    [InlineData("", false)]
    public void Iban(string value, bool good) => Assert.Equal(good, BankRules.IsIban(value));

    [Theory]
    [InlineData("021000021", true)]
    [InlineData("021000022", false)]
    [InlineData("000000000", false)]
    [InlineData("02100002", false)]
    public void Aba(string value, bool good) => Assert.Equal(good, BankRules.IsAba(value));

    [Theory]
    [InlineData("IN", "account=123456789 ifsc=HDFC0001234", "")]
    [InlineData("IN", "account=000000000 ifsc=HDFC1001234", "account,ifsc")]
    [InlineData("IN", "", "account,ifsc")]
    [InlineData("US", "account=12345 aba=021000021", "")]
    [InlineData("US", "account=123 aba=021000021", "account")]
    [InlineData("GB", "account=31926819 sortCode=601613", "")]
    [InlineData("GB", "account=3192681 sortCode=60161", "account,sortCode")]
    [InlineData("DE", "iban=DE89370400440532013000 swift=COBADEFF", "")]
    [InlineData("DE", "iban=DE00 swift=COBADEFF", "iban")]
    [InlineData("SG", "account=1234567 swift=DBSSSGSGXXX routing=7171", "")]
    [InlineData("SG", "swift=DBS", "account,swift")]
    public void By_country(string country, string values, string problems) => Assert.Equal(
        problems,
        string.Join(',', BankRules.Problems(country, values.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToDictionary(v => v.Split('=')[0], v => v.Split('=')[1])).Keys.Order(StringComparer.Ordinal)));

    [Fact]
    public void Spaces_and_hyphens_are_removed() => Assert.Equal("GB82WEST", BankRules.Clean(" gb82-we st "));
}
