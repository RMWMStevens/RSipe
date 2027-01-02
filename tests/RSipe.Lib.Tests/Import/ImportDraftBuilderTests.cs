using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Import;

public sealed class ImportDraftBuilderTests
{
    private static readonly IngredientName[] Catalogue =
    [
        new(1, "bloem", null, "plain flour", null),
        new(2, "ei", "eieren", "egg", "eggs"),
        new(3, "roomboter", null, "butter", "butters", ShortNames: "boter"),
        new(4, "suiker", null, "sugar", null),
        new(5, "avocado", null, "avocado", null),
        new(6, "rode ui", null, "red onion", null),
        new(7, "koriander", null, "coriander", null),
        new(8, "limoensap", null, "lime juice", null),
        new(9, "zout", null, "salt", null),
        new(10, "peper", null, "pepper", null),
    ];

    private static ImportedRecipe Recipe(
        IReadOnlyList<ImportedLine>? ingredients = null, IReadOnlyList<string>? steps = null, string? link = null, string? sourceName = null) =>
        new("Cake", "Nice.", 6, 45, sourceName, link, ingredients ?? [new ImportedLine("200 g bloem", null)], steps ?? ["Bake."]);

    private static ImportDraft Build(ImportedRecipe recipe) =>
        ImportDraftBuilder.Build(recipe, Catalogue, new Dictionary<int, int> { [1] = 120, [3] = 227, [4] = 200 }, "en");

    // "200 g paprika" is the vegetable in Dutch and the spice in English, so the id shows which language read the line.
    [Theory]
    [InlineData("en", "nl", "en", 1)]
    [InlineData("nl", null, "en", 1)]
    [InlineData(null, null, "nl", 1)]
    [InlineData(null, null, "en", 2)]
    public void Build_Paprika_IsReadInThePickedThenTheRecipeThenTheAppLanguage(
        string? pageLanguage, string? pickedLanguage, string appLanguage, int id)
    {
        IngredientName[] peppers =
        [
            new(1, "rode paprika", null, "red pepper", null, ShortNames: "paprika"),
            new(2, "paprikapoeder", null, "paprika", null),
        ];
        // No word here says which language it is, so only the three settings decide.
        var recipe = new ImportedRecipe("", null, null, null, null, null, [new ImportedLine("200 g paprika", null)], [], pageLanguage);

        var draft = ImportDraftBuilder.Build(recipe, peppers, new Dictionary<int, int>(), appLanguage, pickedLanguage);

        Assert.Equal(id, draft.Lines[0].Ingredient?.Id);
    }

    [Fact]
    public void Build_RecipeWithinTheLimits_FillsTheDraftAndTheReport()
    {
        var draft = Build(Recipe(
            [new ImportedLine("1 1/2 cups plain flour", "Dough"), new ImportedLine("2 eieren (groot)", "Dough"), new ImportedLine("bosjes onbekend", null)],
            ["Bake at 350°F.", "Serve."]));

        Assert.Equal("Cake", draft.Name);
        Assert.Equal("Nice.", draft.Description);
        Assert.Equal(6, draft.YieldAmount);
        Assert.Equal(45, draft.ReadyInMinutes);
        Assert.Equal(SourceKind.Own, draft.SourceKind);
        Assert.Equal(["Bake at 175 °C.", "Serve."], draft.Steps);
        Assert.Equal(new ImportDraftLine(180, Unit.Gram, Catalogue[0], "", "Dough", "", false), draft.Lines[0]);
        Assert.Equal(new ImportDraftLine(2, Unit.None, Catalogue[1], "", "Dough", "groot", false), draft.Lines[1]);
        Assert.Equal(new ImportDraftLine(null, Unit.None, null, "bosjes onbekend", null, "", false), draft.Lines[2]);
        // The cup line and the °F step are the two US conversions.
        Assert.Equal(new ImportReport(Ingredients: 3, Steps: 2, UsConverted: 2, Cut: 0), draft.Report);
    }

    [Fact]
    public void Build_PintAndFluidOunceLines_KeepTheUsValueAreMarkedAndCarryTheUkValue()
    {
        var draft = Build(Recipe([new ImportedLine("1 pint milk", null), new ImportedLine("4 fl oz cream", null), new ImportedLine("600ml/1 pint stock", null)]));

        Assert.Equal(new ImportDraftLine(475, Unit.Millilitre, null, "milk", null, "", true, new UkValue(UsUnit.Pint, 570)), draft.Lines[0]);
        Assert.Equal(new ImportDraftLine(120, Unit.Millilitre, null, "cream", null, "", true, new UkValue(UsUnit.FluidOunce, 115)), draft.Lines[1]);
        Assert.Equal(new ImportDraftLine(600, Unit.Millilitre, null, "stock", null, "", false), draft.Lines[2]);
        Assert.Equal(2, draft.Lines.Count(line => line.ToCheck));
    }

    [Fact]
    public void Build_LinkWithASourceName_BecomesAWebsiteSource()
    {
        var draft = Build(Recipe(link: "https://example.com/cake", sourceName: "Example"));

        Assert.Equal(SourceKind.Website, draft.SourceKind);
        Assert.Equal("Example", draft.SourceName);
        Assert.Equal("https://example.com/cake", draft.SourceLink);
    }

    [Fact]
    public void Build_NoSourceName_FallsBackToTheHost_AndAnUnusableLinkMeansOwn()
    {
        Assert.Equal("example.com", Build(Recipe(link: "https://www.example.com/cake")).SourceName);
        Assert.Equal(SourceKind.Own, Build(Recipe(link: "javascript:alert(1)", sourceName: "Evil")).SourceKind);
        Assert.Equal(SourceKind.Own, Build(Recipe(link: "https://example.com/" + new string('a', 500), sourceName: "Long")).SourceKind);
    }

    [Fact]
    public void Build_OverTheLimits_CutsAndSaysSo()
    {
        var ingredients = Enumerable.Range(0, RecipeRules.IngredientsMax + 3).Select(i => new ImportedLine($"{i + 1} g bloem", null)).ToList();
        var steps = Enumerable.Range(0, RecipeRules.StepsMax + 2).Select(i => $"Step {i}").ToList();
        steps[0] = new string('x', RecipeRules.StepTextMax + 10);
        var recipe = Recipe(ingredients, steps) with { Name = new string('n', RecipeRules.NameMax + 5) };

        var draft = Build(recipe);

        Assert.Equal(RecipeRules.IngredientsMax, draft.Lines.Count);
        Assert.Equal(RecipeRules.StepsMax, draft.Steps.Count);
        Assert.Equal(RecipeRules.StepTextMax, draft.Steps[0].Length);
        Assert.Equal(RecipeRules.NameMax, draft.Name.Length);
        // 3 lines + 2 steps dropped, one step and the name shortened.
        Assert.Equal(7, draft.Report.Cut);
    }

    [Fact]
    public void Build_CutInTheMiddleOfAnEmoji_DropsTheWholeEmoji()
    {
        // The emoji is a surrogate pair that starts at the last allowed position.
        var step = new string('x', RecipeRules.StepTextMax - 1) + "😀 and more";

        var draft = Build(Recipe(steps: [step]));

        Assert.Equal(new string('x', RecipeRules.StepTextMax - 1), draft.Steps[0]);
        Assert.Equal(1, draft.Report.Cut);
    }

    [Fact]
    public void Build_LongIngredientName_IsCutAndMarkedToCheck()
    {
        var draft = Build(Recipe([new ImportedLine("2 " + new string('z', RecipeRules.IngredientNameMax + 20), null)]));

        Assert.Equal(RecipeRules.IngredientNameMax, draft.Lines[0].NewName.Length);
        Assert.True(draft.Lines[0].ToCheck);
        Assert.Equal(1, draft.Report.Cut);
    }

    [Fact]
    public void Build_BlankLinesAndSteps_AreLeftOut_AndBadNumbersFallBack()
    {
        var recipe = Recipe([new ImportedLine("  ", null), new ImportedLine("-", null), new ImportedLine("1 ei", null)], ["", "-", "Cook."]) with { YieldAmount = 5000, ReadyInMinutes = 0 };

        var draft = Build(recipe);

        Assert.Single(draft.Lines);
        Assert.Equal(["Cook."], draft.Steps);
        Assert.Equal(ImportDraftBuilder.DefaultYield, draft.YieldAmount);
        Assert.Null(draft.ReadyInMinutes);
    }

    [Fact]
    public void Build_ThePagesLanguage_IsTheDraftsLanguage()
    {
        var draft = Build(Recipe(steps: ["Cut the onion and add it to the pan.", "Stir in the rice and cook until tender."]) with { Language = "nl-NL" });

        Assert.Equal("nl", draft.Language);
    }

    [Fact]
    public void Build_NoLanguageOnThePage_GuessesItFromTheText()
    {
        var english = Build(Recipe(steps: ["Cut the onion and add it to the pan.", "Stir in the rice and cook until tender."]));
        var dutch = Build(Recipe(steps: ["Snijd de ui en doe hem in een pan.", "Voeg de rijst toe en kook tot de rijst gaar is."]));

        Assert.Equal(("en", "nl"), (english.Language, dutch.Language));
    }

    [Fact]
    public void Build_NoLanguageAndTooLittleText_LeavesTheLanguageEmpty()
    {
        Assert.Null(Build(Recipe(steps: ["Bakken."])).Language);
    }

    [Fact]
    public void Build_AnotherLanguageOnThePage_FallsBackToTheGuess()
    {
        var draft = Build(Recipe(steps: ["Snijd de ui en doe hem in een pan.", "Voeg de rijst toe en kook tot de rijst gaar is."]) with { Language = "de" });

        Assert.Equal("nl", draft.Language);
    }

    [Fact]
    public void Build_RecipeWithALink_GivesADraftThatPassesTheSaveRulesTheEditorChecks()
    {
        var draft = Build(Recipe(link: "https://example.com/cake", sourceName: "Example"));

        var save = new RecipeSave(
            draft.Name, draft.Description, RecipeTypes.Dinner, draft.YieldAmount, YieldUnit.People, draft.ReadyInMinutes, StepLayout.OneList,
            draft.SourceKind, draft.SourceName, null, draft.SourceLink, 0,
            [.. draft.Lines.Select(line => new RecipeIngredientSave(line.Amount, line.Unit, line.Ingredient?.Id, line.Ingredient is null ? line.NewName : null, "en", line.Section, line.Note, false))],
            [.. draft.Steps.Select(step => new RecipeStep(step, null, false))]);

        Assert.Empty(RecipeRules.CheckPublish(save));
    }

    [Theory]
    [InlineData("Ingredients")]
    [InlineData("Ingrediënten:")]
    [InlineData("## Ingredients")]
    [InlineData("INGREDIENTS")]
    public void Build_ASectionThatIsAnIngredientsHeading_IsDropped(string section)
    {
        var draft = Build(Recipe([new ImportedLine("200 g bloem", section)]));

        Assert.Null(draft.Lines[0].Section);
    }

    [Fact]
    public void Build_OtherSections_Stay()
    {
        var draft = Build(Recipe([new ImportedLine("200 g bloem", "Dough"), new ImportedLine("2 eieren", "For the sauce")]));

        Assert.Equal("Dough", draft.Lines[0].Section);
        Assert.Equal("For the sauce", draft.Lines[1].Section);
    }

    [Fact]
    public void Build_ParserMatch_KeepsItsResultAndIgnoresTheSuggestion()
    {
        var draft = Build(Recipe([new ImportedLine("200 g bloem", null, "2 ei")]));

        var line = Assert.Single(draft.Lines);
        Assert.Equal(Catalogue[0], line.Ingredient);
        Assert.Equal(200, line.Amount);
        Assert.False(line.ToCheck);
        Assert.Null(line.SourceText);
    }

    [Fact]
    public void Build_ParserSplit_KeepsEveryPartAndIgnoresTheSuggestion()
    {
        var draft = Build(Recipe([new ImportedLine("zout en peper", null, "2 ei")]));

        Assert.Equal([9, 10], draft.Lines.Select(line => line.Ingredient!.Id));
        Assert.All(draft.Lines, line => Assert.Null(line.SourceText));
    }

    [Fact]
    public void Build_ExactSuggestionOnAParserMiss_PicksTheIngredientAndKeepsTheOriginalWords()
    {
        var draft = Build(Recipe([new ImportedLine("50 g koude boter", null, "50 g roomboter, koud")]));

        var line = Assert.Single(draft.Lines);
        Assert.Equal(Catalogue[2], line.Ingredient);
        Assert.Equal(50, line.Amount);
        Assert.Equal(Unit.Gram, line.Unit);
        Assert.Equal("koud", line.Note);
        Assert.True(line.ToCheck);
        Assert.Equal("50 g koude boter", line.SourceText);
    }

    [Fact]
    public void Build_SuggestionWithAWeightAndPackWord_UsesTheFinalIngredientName()
    {
        var draft = Build(Recipe([new ImportedLine("400 g blik fijne suiker", null, "400 g blik suiker, fijn")]));

        var line = Assert.Single(draft.Lines);
        Assert.Equal(400, line.Amount);
        Assert.Equal(Unit.Gram, line.Unit);
        Assert.Equal(Catalogue[3], line.Ingredient);
        Assert.Equal("blik, fijn", line.Note);
        Assert.Equal("400 g blik fijne suiker", line.SourceText);
    }

    [Theory]
    [InlineData("50 g Boter")]
    [InlineData("50 g all-purpose flour")]
    [InlineData("50 g butters")]
    [InlineData("50 g Butter")]
    [InlineData("50 g geitenboter")]
    [InlineData("50 g room...boter")]
    [InlineData("zout en peper")]
    public void Build_SuggestionThatIsNotOneExactName_KeepsTheOriginalLine(string suggestedText)
    {
        var draft = Build(Recipe([new ImportedLine("50 g koude boter", null, suggestedText)]));

        var line = Assert.Single(draft.Lines);
        Assert.Null(line.Ingredient);
        Assert.Equal("koude boter", line.NewName);
        Assert.Equal(50, line.Amount);
        Assert.Null(line.SourceText);
    }

    [Fact]
    public void Build_ReadableAmountInTheOriginalLine_WinsOverTheSuggestionsAmount()
    {
        var draft = Build(Recipe([new ImportedLine("2 el koude boter", null, "3 el roomboter")]));

        var line = Assert.Single(draft.Lines);
        Assert.Equal(2, line.Amount);
        Assert.Equal(Unit.Tablespoon, line.Unit);
        Assert.Equal(Catalogue[2], line.Ingredient);
    }

    [Theory]
    [InlineData("2 heaped tablespoons sugar", "2 tbsp sugar, heaped", "heaped")]
    [InlineData("2 volle eetlepels fijne suiker", "2 el suiker, vol, fijn", "vol, fijn")]
    public void Build_OriginalAmountWithoutAUnit_UsesTheSuggestionsUnitWhenTheAmountsMatch(
        string original, string suggestedText, string note)
    {
        var draft = Build(Recipe([new ImportedLine(original, null, suggestedText)]));

        var line = Assert.Single(draft.Lines);
        Assert.Equal(2, line.Amount);
        Assert.Equal(Unit.Tablespoon, line.Unit);
        Assert.Equal(Catalogue[3], line.Ingredient);
        Assert.Equal(note, line.Note);
        Assert.Equal(original, line.SourceText);
    }

    [Theory]
    [InlineData("1/3 cup melted butter", "1/3 cup butter, melted", 76, 3, "melted")]
    [InlineData("1 cup superfine sugar", "1 cup sugar, superfine", 200, 4, "superfine")]
    public void Build_CupInTheOriginalLine_UsesThePickedIngredientsGramsPerCup(
        string original, string suggestedText, int amount, int id, string note)
    {
        var draft = Build(Recipe([new ImportedLine(original, null, suggestedText)]));

        var line = Assert.Single(draft.Lines);
        Assert.Equal(amount, line.Amount);
        Assert.Equal(Unit.Gram, line.Unit);
        Assert.Equal(id, line.Ingredient!.Id);
        Assert.Equal(note, line.Note);
        Assert.Equal(original, line.SourceText);
    }

    [Theory]
    [InlineData(294, 99665, Unit.Gram)]
    [InlineData(295, 69795, Unit.Millilitre)]
    public void Build_CupReconversionNearTheAmountLimit_UsesOnlyAReadableResult(int cups, int amount, Unit unit)
    {
        IngredientName[] catalogue = [.. Catalogue, new(11, "honing", null, "honey", null)];
        var original = $"{cups} cups melted honey";
        var recipe = Recipe([new ImportedLine(original, null, "1 cup honey")]);

        var draft = ImportDraftBuilder.Build(recipe, catalogue, new Dictionary<int, int> { [11] = 339 }, "en");

        var line = Assert.Single(draft.Lines);
        Assert.Equal(amount, line.Amount);
        Assert.Equal(unit, line.Unit);
        Assert.Equal(11, line.Ingredient!.Id);
        Assert.Equal(original, line.SourceText);
    }

    [Theory]
    [InlineData("avocados - 3", "3 avocado", 3, Unit.None, 5, "")]
    [InlineData("red onion half", "1/2 rode ui", 0.5, Unit.None, 6, "")]
    [InlineData("lime juice 2 tbsp", "2 tbsp limoensap", 2, Unit.Tablespoon, 8, "")]
    [InlineData("coriander handful", "1 koriander, handful", 1, Unit.None, 7, "handful")]
    public void Build_AmountAfterTheName_UsesTheSuggestionsAmount(
        string original, string suggestedText, double amount, Unit unit, int id, string note)
    {
        var draft = Build(Recipe([new ImportedLine(original, null, suggestedText)]));

        var line = Assert.Single(draft.Lines);
        Assert.Equal((decimal)amount, line.Amount);
        Assert.Equal(unit, line.Unit);
        Assert.Equal(id, line.Ingredient!.Id);
        Assert.Equal(note, line.Note);
        Assert.Equal(original, line.SourceText);
        Assert.True(line.ToCheck);
    }

    [Fact]
    public void Build_GapInTheIngredientName_UsesTheSuggestionAndKeepsTheReadableSource()
    {
        var draft = Build(Recipe([new ImportedLine("50 g kou... boter", null, "50 g roomboter, koud")]));

        var line = Assert.Single(draft.Lines);
        Assert.Equal(Catalogue[2], line.Ingredient);
        Assert.Equal(50, line.Amount);
        Assert.Equal("50 g kou... boter", line.SourceText);
        Assert.True(line.ToCheck);
    }

    [Fact]
    public void Build_GapInTheAmount_StaysWhenTheSuggestionKeepsIt()
    {
        var draft = Build(Recipe([new ImportedLine("... g koude boter", null, "... g roomboter, koud")]));

        var line = Assert.Single(draft.Lines);
        Assert.Equal(Catalogue[2], line.Ingredient);
        Assert.Null(line.Amount);
        Assert.Contains("...", line.Note, StringComparison.Ordinal);
        Assert.Contains("koud", line.Note, StringComparison.Ordinal);
        Assert.Equal("... g koude boter", line.SourceText);
    }

    [Fact]
    public void Build_GapInTheAmount_IsNotFilledByTheSuggestion()
    {
        var draft = Build(Recipe([new ImportedLine("... g koude boter", null, "50 g roomboter")]));

        var line = Assert.Single(draft.Lines);
        Assert.Null(line.Ingredient);
        Assert.Null(line.Amount);
        Assert.Contains("...", line.Note, StringComparison.Ordinal);
        Assert.Null(line.SourceText);
    }

    [Theory]
    [InlineData("1... g koude boter", "150 g roomboter, koud")]
    [InlineData("1... g koude boter", "1 g roomboter, koud")]
    [InlineData("1 ... g koude boter", "1 g roomboter, koud")]
    [InlineData("1/... g koude boter", "1 g roomboter, koud")]
    [InlineData("1-... g koude boter", "1 g roomboter, koud")]
    [InlineData("1//... g koude boter", "1 g roomboter, koud")]
    [InlineData("1-/... g koude boter", "1 g roomboter, koud")]
    [InlineData("1 to ... g koude boter", "1 g roomboter, koud")]
    [InlineData("1 tot ... g koude boter", "1 g roomboter, koud")]
    [InlineData("1 to... g koude boter", "1 g roomboter, koud")]
    [InlineData("1 tot… g koude boter", "1 g roomboter, koud")]
    [InlineData("1 to tot ... g koude boter", "1 g roomboter, koud")]
    [InlineData("1 to - ... g koude boter", "1 g roomboter, koud")]
    [InlineData("1 - to ... g koude boter", "1 g roomboter, koud")]
    [InlineData("1-2 to ... g koude boter", "1 g roomboter, koud")]
    [InlineData("1,... g koude boter", "1 g roomboter, koud")]
    [InlineData("1 + ... g koude boter", "1 g roomboter, koud")]
    [InlineData("1 x... g koude boter", "1 g roomboter, koud")]
    [InlineData("1 t/m ... g koude boter", "1 g roomboter, koud")]
    [InlineData("1½... g koude boter", "1 1/2 g roomboter, koud")]
    [InlineData("1... to 2 g koude boter", "2 g roomboter, koud")]
    [InlineData("koude boter ...50 g", "50 g roomboter, koud")]
    [InlineData("koude boter ...½ el", "1/2 el roomboter, koud")]
    [InlineData("koude boter ... to 50 g", "50 g roomboter, koud")]
    [InlineData("koude boter 1 ... - 2 g", "2 g roomboter, koud")]
    [InlineData("avocados - ...", "3 avocado")]
    [InlineData("koude boter ... g", "50 g roomboter, koud")]
    public void Build_GapWithoutAnAmount_IsNotFilledByANumberTheOriginalDoesNotHold(
        string original, string suggestedText)
    {
        var draft = Build(Recipe([new ImportedLine(original, null, suggestedText)]));

        var line = Assert.Single(draft.Lines);
        Assert.Null(line.Ingredient);
        Assert.Null(line.Amount);
        Assert.Null(line.SourceText);
    }

    [Theory]
    [InlineData("avocados - 3 ...")]
    [InlineData("avocados ... - 3")]
    [InlineData("avocados... 3")]
    public void Build_GapWithoutAnAmount_UsesTheSuggestionWhenItsNumberStandsInTheOriginal(string original)
    {
        var draft = Build(Recipe([new ImportedLine(original, null, "3 avocado")]));

        var line = Assert.Single(draft.Lines);
        Assert.Equal(3, line.Amount);
        Assert.Equal(Catalogue[4], line.Ingredient);
        Assert.Equal(original, line.SourceText);
    }

    [Fact]
    public void Build_GapWhereTheAmountStands_KeepsTheIngredientAndTheGapInTheNote()
    {
        var draft = Build(Recipe([new ImportedLine("… g bloem", null)]));

        Assert.Null(draft.Lines[0].Amount);
        Assert.Equal(Catalogue[0], draft.Lines[0].Ingredient);
        Assert.Equal("...", draft.Lines[0].Note);
        Assert.True(draft.Lines[0].ToCheck);
    }
}
