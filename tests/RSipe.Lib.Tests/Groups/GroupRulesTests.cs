using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Groups;

public sealed class GroupRulesTests
{
    [Theory]
    [InlineData("Home", null)]
    [InlineData("  Home  ", null)]
    [InlineData("a", null)]
    [InlineData("", RecipeRule.Required)]
    [InlineData("   ", RecipeRule.Required)]
    [InlineData(null, RecipeRule.Required)]
    [InlineData("Home\nHome", RecipeRule.ControlCharacters)]
    [InlineData("Ask bit.ly/abc", RecipeRule.LinkInText)]
    [InlineData("oma@voorbeeld.nl", RecipeRule.EmailInText)]
    [InlineData("App 06 12345678", RecipeRule.PhoneInText)]
    public void CheckName_ReportsTheRuleTheCleanedNameBreaks(string? name, RecipeRule? rule)
    {
        var broken = GroupRules.CheckName(name);

        Assert.Equal(rule, broken?.Rule);
        Assert.Equal(rule is null ? null : "name", broken?.Field);
    }

    [Fact]
    public void CheckName_CountsTheTrimmedName_AgainstTheLimit()
    {
        Assert.Null(GroupRules.CheckName(new string('a', GroupRules.NameMax)));
        Assert.Null(GroupRules.CheckName("  " + new string('a', GroupRules.NameMax) + "  "));
        Assert.Equal(RecipeRule.TooLong, GroupRules.CheckName(new string('a', GroupRules.NameMax + 1))?.Rule);
    }

    [Fact]
    public void Clean_TrimsTheName_TakesOutInvisibleCharacters_AndGivesAnEmptyOneForNull()
    {
        // A zero-width space inside, and only invisible characters.
        Assert.Equal("Home", GroupRules.Clean("  Ho" + (char)0x200B + "me "));
        Assert.Equal("", GroupRules.Clean(new string((char)0x202E, 2)));
        Assert.Equal("", GroupRules.Clean(null));
    }
}
