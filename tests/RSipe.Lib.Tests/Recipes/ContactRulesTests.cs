using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

// The rules for contact details and invisible characters, on every text of a recipe and of a variation.
public sealed class ContactRulesTests
{
    private const string Link = "bit.ly/abc";

    private static RecipeIngredientSave NewLine(string name = "Kecap", string? section = null, string? note = null) =>
        new(1m, Unit.Piece, null, name, "en", section, note, false);

    private static RecipeSave With(
        string name = "Satay",
        string? description = null,
        RecipeIngredientSave? line = null,
        string step = "Cook the rice.",
        RecipeVariationSave? variation = null,
        SourceKind source = SourceKind.Own,
        string? sourceName = null,
        string? sourceBrand = null) => new(
        name, description, RecipeTypes.Dinner, 4, YieldUnit.People, 40, StepLayout.PrepFirst, source, sourceName, sourceBrand,
        source == SourceKind.Website ? "https://example.org/satay" : null, 1,
        [line ?? NewLine()], [new RecipeStep(step, 10, false)], variation is null ? null : [variation]);

    private static RecipeVariationSave Variation(string name = "Vegan", string step = "Fry the tofu.", RecipeIngredientSave? to = null) => new(
        name,
        [new RecipeVariationChangeSave(VariationChangeKind.Add, null, to ?? NewLine("Tofu"))],
        [new RecipeVariationStep(step, null, false, 0, null)]);

    public static TheoryData<string, RecipeSave> Fields() => new()
    {
        { "name", With(name: Link) },
        { "description", With(description: $"Great.\nMore at {Link}") },
        { "steps[0].text", With(step: $"See {Link}") },
        { "ingredients[0].ingredient", With(line: NewLine(Link)) },
        { "ingredients[0].section", With(line: NewLine(section: Link)) },
        { "ingredients[0].note", With(line: NewLine(note: Link)) },
        { "variations[0].name", With(variation: Variation(name: Link)) },
        { "variations[0].steps[0].text", With(variation: Variation(step: Link)) },
        { "variations[0].changes[0].to.ingredient", With(variation: Variation(to: NewLine(Link))) },
        { "variations[0].changes[0].to.section", With(variation: Variation(to: NewLine("Tofu", section: Link))) },
        { "variations[0].changes[0].to.note", With(variation: Variation(to: NewLine("Tofu", note: Link))) },
    };

    [Theory]
    [MemberData(nameof(Fields))]
    public void CheckSave_ALinkInAField_IsReportedOnItWithTheBit(string field, RecipeSave save) =>
        Assert.Equal(new RuleError(field, RecipeRule.LinkInText, Link), Assert.Single(RecipeRules.CheckSave(save)));

    [Theory]
    [InlineData("Mail oma@example.com", RecipeRule.EmailInText, "oma@example.com")]
    [InlineData("Bel 0612345678", RecipeRule.PhoneInText, "0612345678")]
    public void CheckSave_EmailAndPhone_HaveTheirOwnRule(string step, RecipeRule rule, string bit) =>
        Assert.Equal(new RuleError("steps[0].text", rule, bit), Assert.Single(RecipeRules.CheckSave(With(step: step))));

    [Fact]
    public void CheckContributed_ReportsTheFieldsOfTheVariation()
    {
        var save = new ContributedVariationSave(1, Link, [new RecipeVariationChangeSave(VariationChangeKind.Add, null, NewLine("Tofu", note: "0612345678"))],
            [new RecipeVariationStep("Mail oma@example.com", null, false, 0, null)]);

        var errors = RecipeRules.CheckContributed(save, 1, 1, []);

        Assert.Equal(
            [("variations[0].name", RecipeRule.LinkInText), ("variations[0].changes[0].to.note", RecipeRule.PhoneInText), ("variations[0].steps[0].text", RecipeRule.EmailInText)],
            errors.Select(error => (error.Field, error.Rule)));
    }

    [Theory]
    [InlineData(SourceKind.Website)]
    [InlineData(SourceKind.Product)]
    public void CheckSave_SourceNameAndBrand_AllowABareDomain(SourceKind source) =>
        Assert.Empty(RecipeRules.CheckSave(With(source: source, sourceName: "example.net", sourceBrand: "example.com")));

    [Theory]
    [InlineData("https://example.net", RecipeRule.LinkInText)]
    [InlineData("www.example.net", RecipeRule.LinkInText)]
    [InlineData("example.net and bit.ly/abc", RecipeRule.LinkInText)]
    [InlineData("oma@example.com", RecipeRule.EmailInText)]
    [InlineData("0612345678", RecipeRule.PhoneInText)]
    public void CheckSave_SourceNameAndBrand_RefuseTheRest(string text, RecipeRule rule)
    {
        var errors = RecipeRules.CheckSave(With(source: SourceKind.Product, sourceName: text, sourceBrand: text));

        Assert.Equal([("sourceBrand", rule), ("sourceName", rule)], errors.Select(error => (error.Field, error.Rule)));
    }

    [Fact]
    public void Clean_TakesInvisibleCharactersOutOfEveryText()
    {
        const string Dirty = "a\u200Bb\u202E";
        var save = With(
            name: Dirty,
            description: Dirty,
            line: NewLine(Dirty, Dirty, Dirty),
            step: Dirty,
            variation: Variation(Dirty, Dirty, NewLine(Dirty, Dirty, Dirty)),
            source: SourceKind.Product,
            sourceName: Dirty,
            sourceBrand: Dirty);

        var clean = RecipeCleaning.Clean(save);

        var texts = new[]
        {
            clean.Name, clean.Description, clean.SourceName, clean.SourceBrand, clean.Ingredients[0].NewIngredientName, clean.Ingredients[0].Section,
            clean.Ingredients[0].Note, clean.Steps[0].Text, clean.Variations![0].Name, clean.Variations[0].Steps[0].Text,
            clean.Variations[0].Changes[0].To!.NewIngredientName, clean.Variations[0].Changes[0].To!.Section, clean.Variations[0].Changes[0].To!.Note,
        };
        Assert.All(texts, text => Assert.Equal("ab", text));
    }

    [Fact]
    public void Clean_ContributedSave_AndAFieldLeftEmptyIsRequired()
    {
        var save = new ContributedVariationSave(1, "\u200B\u200B", [], [new RecipeVariationStep("\u200B\u2060", null, false, 0, null)]);

        var errors = RecipeRules.CheckContributed(RecipeCleaning.Clean(save), 1, 1, []);

        Assert.Equal([("variations[0].name", RecipeRule.Required), ("variations[0].steps[0].text", RecipeRule.Required)], errors.Select(error => (error.Field, error.Rule)));
    }

    [Fact]
    public void Clean_MissingListsAndEntries_StayMissing()
    {
        var save = With() with { Ingredients = null!, Steps = [null!], Variations = null };

        var clean = RecipeCleaning.Clean(save);

        Assert.Null(clean.Ingredients);
        Assert.Null(Assert.Single(clean.Steps));
        Assert.Null(clean.Variations);
    }
}
