using RSipe.Lib.Cooking;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Cooking;

public sealed class PrepAheadTests
{
    private static AppliedStep Step(string text, bool prep = false) => new(new RecipeStep(text, null, prep), false, []);

    [Fact]
    public void Of_PrepFirstWithAPrepList_IsExactlyThatList()
    {
        // "Chop the onion" is in the cook list: the author's Prep list wins over the words.
        var steps = CookingSteps.Of(StepLayout.PrepFirst, [Step("Chop the onion"), Step("Weigh the rice", prep: true), Step("Fry it"), Step("Soak the beans", prep: true)]);

        var found = PrepAhead.Of(steps);

        Assert.Equal([1, 2], found.Numbers);
        Assert.False(found.ByWords);
    }

    [Fact]
    public void Of_PrepFirstWithNoPrepStep_AsImported_UsesTheWords()
    {
        var steps = CookingSteps.Of(StepLayout.PrepFirst, [Step("Preheat the oven to 200 °C"), Step("Chop the onion and fry it"), Step("Snijd de wortel"), Step("Bake for 20 minutes")]);

        var found = PrepAhead.Of(steps);

        Assert.Equal([1, 3], found.Numbers);
        Assert.True(found.ByWords);
    }

    [Fact]
    public void Of_OneListWithStaleIsPrepFlags_IgnoresTheFlags()
    {
        var steps = CookingSteps.Of(StepLayout.OneList, [Step("Mix everything", prep: true), Step("Marineer de kip"), Step("Bake it", prep: true)]);

        var found = PrepAhead.Of(steps);

        Assert.Equal([2], found.Numbers);
        Assert.True(found.ByWords);
    }

    [Fact]
    public void Of_AVariationThatAddsAPrepStep_NumbersItWithTheOthers()
    {
        var plain = CookingSteps.Of(StepLayout.OneList, [Step("Boil the rice"), Step("Serve")]);
        var withOwn = CookingSteps.Of(StepLayout.OneList, [Step("Boil the rice"), Step("Soak the raisins"), Step("Serve")]);

        Assert.Empty(PrepAhead.Of(plain).Numbers);
        Assert.Equal([2], PrepAhead.Of(withOwn).Numbers);
    }

    [Fact]
    public void Of_NoStepsFound_IsEmpty()
    {
        var steps = CookingSteps.Of(StepLayout.PrepFirst, [Step("Mix"), Step("Bake")]);

        Assert.Empty(PrepAhead.Of(steps).Numbers);
    }
}
