using Microsoft.Extensions.Localization;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

public sealed class ContactTextClientTests
{
    private static readonly IStringLocalizer<Strings> English = new EnglishWords();
    private static readonly string ZeroWidth = ((char)0x200B).ToString();

    [Fact]
    public void ToSave_OfADraftWithInvisibleCharacters_TakesThemOutOfTheDraftToo()
    {
        var editor = new RecipeEditor();
        editor.Load(new RecipeDetails(
            7, "So" + ZeroWidth + "up", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList,
            SourceKind.Own, null, null, null, false, true, "Ann", 1,
            [new RecipeIngredientLine(1m, Unit.Piece, new IngredientName(1, "ui", null, "onion", null), null, null, false)],
            [new RecipeStep("Boi" + ZeroWidth + "l.", null, false)], [], []));

        var (save, _) = editor.ToSave();

        Assert.Equal(("Soup", "Soup"), (save.Name, editor.Draft!.Name));
        Assert.Equal(("Boil.", "Boil."), (save.Steps[0].Text, editor.Draft.Steps[0].Text));
    }

    [Theory]
    [InlineData(null, "Remove the link: only the source link may hold a link.")]
    [InlineData("bit.ly/abc", "Remove \"bit.ly/abc\": only the source link may hold a link.")]
    public void Rule_ALink_NamesTheBitWhenThereIsOne(string? bit, string expected) =>
        Assert.Equal(expected, RecipeText.Rule(English, new RuleError("name", RecipeRule.LinkInText, bit)));

    [Fact]
    public void Rule_ALongBit_IsCutShort()
    {
        var text = RecipeText.Rule(English, new RuleError("name", RecipeRule.LinkInText, "example.com/" + new string('a', 80)));

        Assert.DoesNotContain(new string('a', 40), text, StringComparison.Ordinal);
    }

    [Fact]
    public void NameError_OfAGroupName_NamesNoSourceLink()
    {
        var link = GroupText.NameError(English, new RuleError("name", RecipeRule.LinkInText, "bit.ly/abc"));

        Assert.Equal("Remove \"bit.ly/abc\": a link may not go here.", link);
        Assert.Equal(English["GroupNameInvalid", 60].Value, GroupText.NameError(English, null));
    }
}
