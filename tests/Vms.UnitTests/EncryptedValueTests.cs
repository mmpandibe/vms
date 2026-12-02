using Vms.Security;
using Xunit;

namespace Vms.UnitTests;

public class EncryptedValueTests
{
    [Fact]
    public void Text_form_never_shows_the_content() =>
        Assert.Equal("[encrypted]", new EncryptedValue([1, 2, 3]).ToString());

    [Fact]
    public void Access_without_a_rule_is_none() => Assert.Equal(FieldAccess.None, default);
}
