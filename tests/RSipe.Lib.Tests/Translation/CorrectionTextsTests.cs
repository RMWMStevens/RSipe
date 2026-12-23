using RSipe.Lib.Recipes;
using RSipe.Lib.Translation;

namespace RSipe.Lib.Tests.Translation;

// The rules and the grouping of a member's correction of a machine translation.
public sealed class CorrectionTextsTests
{
    [Theory]
    [InlineData("recipe", "name", CorrectionTextKind.Name)]
    [InlineData("recipe", "description", CorrectionTextKind.Description)]
    [InlineData("recipe", "step:2", CorrectionTextKind.Step)]
    [InlineData("recipe", "line:1:section", CorrectionTextKind.Section)]
    [InlineData("recipe", "line:1:note", CorrectionTextKind.Note)]
    [InlineData("v:0", "v:0:name", CorrectionTextKind.VariationName)]
    [InlineData("v:0", "v:0:step:1", CorrectionTextKind.Step)]
    [InlineData("v:0", "v:0:change:2:section", CorrectionTextKind.Section)]
    [InlineData("v:0", "v:0:change:2:note", CorrectionTextKind.Note)]
    [InlineData("c:12", "name", CorrectionTextKind.VariationName)]
    [InlineData("c:12", "step:0", CorrectionTextKind.Step)]
    [InlineData("c:12", "change:0:note", CorrectionTextKind.Note)]
    public void KindOf_ComesFromTheOwnerAndTheKey(string owner, string key, CorrectionTextKind expected) =>
        Assert.Equal(expected, CorrectionTexts.KindOf(owner, key));

    [Fact]
    public void LimitOf_IsTwiceTheFieldsOwnLimit()
    {
        Assert.Equal(2 * RecipeRules.NameMax, CorrectionTexts.LimitOf(CorrectionTextKind.Name));
        Assert.Equal(4000, CorrectionTexts.LimitOf(CorrectionTextKind.Description));
        Assert.Equal(4000, CorrectionTexts.LimitOf(CorrectionTextKind.Step));
        Assert.Equal(2 * RecipeRules.SectionMax, CorrectionTexts.LimitOf(CorrectionTextKind.Section));
        Assert.Equal(2 * RecipeRules.NoteMax, CorrectionTexts.LimitOf(CorrectionTextKind.Note));
        Assert.Equal(2 * RecipeRules.VariationNameMax, CorrectionTexts.LimitOf(CorrectionTextKind.VariationName));
    }

    [Fact]
    public void RulesBroken_RejectsAnEmptyText() =>
        Assert.Contains(RecipeRule.Required, CorrectionTexts.RulesBroken(CorrectionTextKind.Name, "  "));

    [Fact]
    public void RulesBroken_RejectsATextOverTwiceTheLimit() =>
        Assert.Contains(RecipeRule.TooLong, CorrectionTexts.RulesBroken(CorrectionTextKind.Name, new string('x', 2 * RecipeRules.NameMax + 1)));

    [Theory]
    [InlineData("See https://example.com", RecipeRule.LinkInText)]
    [InlineData("Mail me at cook@example.test", RecipeRule.EmailInText)]
    [InlineData("Call 0612345678", RecipeRule.PhoneInText)]
    public void RulesBroken_RejectsContactDetails(string text, RecipeRule rule) =>
        Assert.Contains(rule, CorrectionTexts.RulesBroken(CorrectionTextKind.Step, text));

    [Fact]
    public void RulesBroken_AllowsALineBreakOnlyInADescriptionAndAStep()
    {
        Assert.Contains(RecipeRule.ControlCharacters, CorrectionTexts.RulesBroken(CorrectionTextKind.Name, "Pea\nsoup"));
        Assert.Empty(CorrectionTexts.RulesBroken(CorrectionTextKind.Description, "Thick soup.\nBetter the next day."));
        Assert.Empty(CorrectionTexts.RulesBroken(CorrectionTextKind.Step, "Cook.\nServe."));
    }

    [Fact]
    public void RulesBroken_RemovesInvisibleCharactersFirst() =>
        Assert.Empty(CorrectionTexts.RulesBroken(CorrectionTextKind.Name, "Pea\u200Bsoup"));

    [Fact]
    public void RulesBroken_ATextAtTheLimitWithASpaceAtAnEnd_IsAccepted() =>
        Assert.Empty(CorrectionTexts.RulesBroken(CorrectionTextKind.Name, new string('x', 2 * RecipeRules.NameMax) + " "));

    // A heading over lines 8 to 11: by key, line 10 would come before line 8.
    [Fact]
    public void FieldsOf_AHeadingOverLines8To11_TakesTheFirstLineAsTheRecipeReads()
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var line = 8; line <= 11; line++)
        {
            texts[$"line:{line}:section"] = "For the sauce";
        }
        texts["line:9:note"] = "Finely chopped";
        var rows = texts.Select(pair => new CorrectionRow(pair.Key, TextHash.Of(pair.Value), $"[{pair.Key}]", null, null)).ToArray();

        var fields = CorrectionTexts.FieldsOf("recipe", texts, rows);

        Assert.Equal(new[] { "line:8:section", "line:9:note" }, fields.Select(field => field.Key).ToArray());
    }

    [Fact]
    public void FieldsOf_ADescriptionEqualToTheName_TakesNoLineBreak()
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal) { ["name"] = "Pea soup", ["description"] = "Pea soup", ["step:0"] = "Cook." };
        var rows = texts.Select(pair => new CorrectionRow(pair.Key, TextHash.Of(pair.Value), $"[{pair.Value}]", null, null)).ToArray();

        var fields = CorrectionTexts.FieldsOf("recipe", texts, rows);

        Assert.Equal(new[] { false, true }, fields.Select(field => field.LineBreaks).ToArray());
    }

    // A heading over three ingredient lines is one original text in three places: one field.
    [Fact]
    public void FieldsOf_GroupsTheSameOriginalIntoOneField()
    {
        var heading = TextHash.Of("For the sauce");
        var texts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["name"] = "Pea soup",
            ["line:0:section"] = "For the sauce",
            ["line:1:section"] = "For the sauce",
            ["line:2:section"] = "For the sauce",
        };
        var rows = new[]
        {
            new CorrectionRow("name", TextHash.Of("Pea soup"), "Erwtensoep", null, null),
            new CorrectionRow("line:0:section", heading, "Voor de saus", null, null),
            new CorrectionRow("line:1:section", heading, "Voor de saus", null, null),
            new CorrectionRow("line:2:section", heading, "Voor de saus", null, null),
        };

        var fields = CorrectionTexts.FieldsOf("recipe", texts, rows);

        Assert.Equal(2, fields.Count);
        var field = Assert.Single(fields, f => f.Key == "line:0:section");
        Assert.Equal(heading, field.Hash);
        Assert.Equal("For the sauce", field.Original);
        Assert.Equal("Voor de saus", field.Translation);
    }

    [Fact]
    public void FieldsOf_SkipsARowWhoseOriginalChanged()
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal) { ["name"] = "Pea soup" };
        var rows = new[] { new CorrectionRow("name", TextHash.Of("Old name"), "Erwtensoep", null, null) };

        Assert.Empty(CorrectionTexts.FieldsOf("recipe", texts, rows));
    }

    [Fact]
    public void FieldsOf_OrdersTheFieldsAsTheRecipeReads()
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["step:0"] = "Cook.",
            ["line:0:note"] = "Finely chopped",
            ["description"] = "Thick soup.",
            ["name"] = "Pea soup",
            ["line:0:section"] = "For the sauce",
        };
        var rows = texts.Select(pair => new CorrectionRow(pair.Key, TextHash.Of(pair.Value), $"[{pair.Key}]", null, null)).ToArray();

        var fields = CorrectionTexts.FieldsOf("recipe", texts, rows);

        Assert.Equal(new[] { "name", "description", "line:0:section", "line:0:note", "step:0" }, fields.Select(field => field.Key).ToArray());
    }

    [Fact]
    public void FieldsOf_CarriesTheCorrectionAndItsCredit()
    {
        var hash = TextHash.Of("Pea soup");
        var texts = new Dictionary<string, string>(StringComparer.Ordinal) { ["name"] = "Pea soup" };
        var rows = new[] { new CorrectionRow("name", hash, "Erwtensoep", "Pea soup machine", "Sam") };

        var field = Assert.Single(CorrectionTexts.FieldsOf("recipe", texts, rows));

        Assert.Equal("Erwtensoep", field.Translation);
        Assert.Equal("Pea soup machine", field.MachineText);
        Assert.Equal("Sam", field.CorrectedBy);
    }
}
