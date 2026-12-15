using RSipe.Lib.Cooking;

namespace RSipe.Lib.Tests.Cooking;

public sealed class PrepWordsTests
{
    [Theory]
    [InlineData("Snijd de ui in ringen.")]
    [InlineData("Snij de wortel fijn")]
    [InlineData("Je kunt de ui snipperen")]
    [InlineData("Hak de peterselie")]
    [InlineData("Marineer de kip een uur")]
    [InlineData("Schil de aardappels")]
    [InlineData("Laat de bonen weken in koud water")]
    [InlineData("Ontdooi de erwten")]
    [InlineData("Weeg de bloem af")]
    [InlineData("Je moet de groenten wassen")]
    [InlineData("Verwarm de oven voor op 200 °C")]
    [InlineData("Verwarm de oven op 200 °C")]
    [InlineData("Verwarm de grill voor")]
    [InlineData("Voorverwarmen op 180 graden")]
    public void IsPrepAhead_DutchSideWork_IsPicked(string text) => Assert.True(PrepWords.IsPrepAhead(text));

    [Theory]
    [InlineData("Chop the onion")]
    [InlineData("Dice the carrots small")]
    [InlineData("Slice the bread")]
    [InlineData("Marinate the chicken for an hour")]
    [InlineData("Peel the potatoes")]
    [InlineData("Grate the cheese")]
    [InlineData("Weigh the flour")]
    [InlineData("Soak the beans overnight")]
    [InlineData("Thaw the peas")]
    [InlineData("Rinse the rice")]
    [InlineData("Preheat the oven to 200 °C")]
    [InlineData("Heat the oven to 200 °C")]
    public void IsPrepAhead_EnglishSideWork_IsPicked(string text) => Assert.True(PrepWords.IsPrepAhead(text));

    [Theory]
    [InlineData("Snijd de ui en fruit hem")]
    [InlineData("Chop the onion and fry it")]
    [InlineData("Hak de ui en bak hem glazig")]
    [InlineData("Slice the steak, then sauté it")]
    [InlineData("Peel the potatoes and boil them")]
    [InlineData("Slice and serve")]
    [InlineData("Add the chopped onion to the pan")]
    [InlineData("Doe de gesneden ui in de pan")]
    [InlineData("Heat the oil in a pan")]
    [InlineData("Bak de pannenkoeken goudbruin")]
    public void IsPrepAhead_StepThatCooks_IsNotPicked(string text) => Assert.False(PrepWords.IsPrepAhead(text));

    [Theory]
    [InlineData("Gebruik een hakbijl")]
    [InlineData("Strooi er schilfertjes zout over")]
    [InlineData("Dit is een slicer")]
    public void IsPrepAhead_WordInsideAnotherWord_IsNotPicked(string text) => Assert.False(PrepWords.IsPrepAhead(text));

    [Fact]
    public void IsPrepAhead_PreheatWithACookingWord_IsPicked() => Assert.True(PrepWords.IsPrepAhead("Preheat the oven and bake the tray for a while"));

    [Fact]
    public void IsPrepAhead_CaseAndAccentsDontCount()
    {
        Assert.True(PrepWords.IsPrepAhead("SNIJD DE UI"));
        Assert.False(PrepWords.IsPrepAhead("Slice the steak and SAUTÉ it"));
    }

    [Fact]
    public void IsPrepAhead_NoSideWork_IsNotPicked()
    {
        Assert.False(PrepWords.IsPrepAhead("Meng alles en roer goed"));
        Assert.False(PrepWords.IsPrepAhead(""));
    }
}
