using RSipe.Lib.Groups;

namespace RSipe.Lib.Tests.Groups;

public sealed class GroupRulesTests
{
    [Theory]
    [InlineData("Home", true)]
    [InlineData("  Home  ", true)]
    [InlineData("a", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void IsValidName_NeedsOneCharacterAfterTrimming(string? name, bool valid) =>
        Assert.Equal(valid, GroupRules.IsValidName(name));

    [Fact]
    public void IsValidName_CountsTheTrimmedName_AgainstTheLimit()
    {
        Assert.True(GroupRules.IsValidName(new string('a', GroupRules.NameMax)));
        Assert.True(GroupRules.IsValidName("  " + new string('a', GroupRules.NameMax) + "  "));
        Assert.False(GroupRules.IsValidName(new string('a', GroupRules.NameMax + 1)));
    }

    [Fact]
    public void Clean_TrimsTheName_AndGivesAnEmptyOneForNull()
    {
        Assert.Equal("Home", GroupRules.Clean("  Home "));
        Assert.Equal("", GroupRules.Clean(null));
    }
}
