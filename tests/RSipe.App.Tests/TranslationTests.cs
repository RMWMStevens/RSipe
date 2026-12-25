using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Tests.Support;
using RSipe.App.Translations;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;
using RSipe.Lib.Translation;

namespace RSipe.App.Tests;

// Machine translation of recipes, with a fake provider: what the sweep translates and when, what readers get, and how it fails.
public sealed class TranslationTests : IAsyncLifetime
{
    private const string Reader = "Reader";
    private const string Contributor = "Bo";

    private readonly FakeTranslator _fake = new();
    private readonly AppFactory _app;
    private HttpClient _author = null!;
    private HttpClient _reader = null!;

    public TranslationTests() => _app = new AppFactory { Translator = _fake };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _author = _app.CreateClientFor(ShareKit.Cook);
        _reader = _app.CreateClientFor(Reader);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task<bool> SweepAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TranslationOrchestrator>().SweepAsync(Token);
    }

    // The satay recipe, written in English unless said otherwise: a recipe is translated from the language its author chose.
    private static RecipeSave Satay(string name = "Chicken satay with rice", string? language = "en") => ShareKit.Satay(name, language: language);

    private static Task<RecipeDetails> PublishAsync(HttpClient client, RecipeSave? save = null) => ShareKit.CreatePublishedAsync(client, save ?? Satay());

    private static async Task<RecipeDetails> GetAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(id), RSipeJsonContext.Default.RecipeDetails, Token))!;

    private static async Task<RecipeSummary[]> ListAsync(HttpClient client, string? search = null) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipes + (search is null ? "" : $"?q={search}"), RSipeJsonContext.Default.RecipeSummaryArray, Token))!;

    private static async Task SaveAsync(HttpClient client, int id, RecipeSave save)
    {
        var response = await client.PutAsync(RecipePaths.Recipe(id), JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Sweep_PublishedRecipe_GivesReadersInTheOtherLanguageTheTranslatedTexts()
    {
        var recipe = await PublishAsync(_author);
        Assert.Null((await GetAsync(_reader, recipe.Id)).Translated);

        Assert.True(await SweepAsync());

        var read = await GetAsync(_reader, recipe.Id);
        var dutch = read.Translated!.Dutch!;
        Assert.Null(read.Translated.English);
        Assert.Equal("[nl] Chicken satay with rice", dutch.Name);
        Assert.Equal("[nl] Sweet and spicy chicken with a quick peanut sauce.", dutch.Description);
        Assert.Equal("[nl] Mix the chicken thigh with the ketjap manis.", dutch.Steps[0].Text);
        Assert.Equal("[nl] For the sauce", dutch.Ingredients[2].Section);
        Assert.Equal("[nl] finely chopped", dutch.Ingredients[2].Note);
        // What is no text, and the original, stay as they are.
        Assert.Equal(15, dutch.Steps[0].DurationMinutes);
        Assert.Equal("Chicken satay with rice", read.Name);
        Assert.Equal("Satay Corner", dutch.SourceName);
        Assert.Same(read, read.In("en"));
        var call = Assert.Single(_fake.Calls);
        Assert.Equal("Chicken satay with rice", call.Texts["name"]);
        Assert.Contains(call.Glossary, entry => entry.English == "onion");
        Assert.Equal(TextLanguage.English, call.From);
    }

    [Fact]
    public async Task Sweep_ADraft_IsNotTranslated()
    {
        await ShareKit.CreateDraftAsync(_author);

        Assert.True(await SweepAsync());

        Assert.Empty(_fake.Calls);
    }

    [Fact]
    public async Task Sweep_AgainWithoutAnEdit_MakesNoCall()
    {
        await PublishAsync(_author);
        await SweepAsync();

        await SweepAsync();

        Assert.Single(_fake.Calls);
    }

    [Fact]
    public async Task Sweep_AfterAnEdit_TranslatesOnlyTheTextThatChanged()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var save = Satay() with
        {
            Version = recipe.Version,
            Steps = [recipe.Steps[0], new RecipeStep("Cook the rice with the onion and the salt, covered.", 12, false)],
        };

        await SaveAsync(_author, recipe.Id, save);
        await SweepAsync();

        Assert.Equal(2, _fake.Calls.Count);
        Assert.Equal(["step:1"], _fake.Calls[1].Texts.Keys);
        var dutch = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("[nl] Mix the chicken thigh with the ketjap manis.", dutch.Steps[0].Text);
        Assert.Equal("[nl] Cook the rice with the onion and the salt, covered.", dutch.Steps[1].Text);
    }

    [Fact]
    public async Task Sweep_StepsInAnotherOrder_KeepTheirTranslations()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();

        await SaveAsync(_author, recipe.Id, Satay() with { Version = recipe.Version, Steps = [recipe.Steps[1], recipe.Steps[0]] });
        await SweepAsync();

        Assert.Single(_fake.Calls);
        var dutch = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("[nl] Cook the rice with the onion and the salt.", dutch.Steps[0].Text);
        Assert.Equal("[nl] Mix the chicken thigh with the ketjap manis.", dutch.Steps[1].Text);
    }

    [Fact]
    public async Task Get_BeforeTheSweepCatchesUpWithAnEdit_ShowsTheOriginalForTheTextThatChanged()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();

        await SaveAsync(_author, recipe.Id, Satay() with
        {
            Version = recipe.Version,
            Steps = [new RecipeStep("Mix the chicken thigh with the ketjap manis, well.", 15, true), recipe.Steps[1]],
        });

        var dutch = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("Mix the chicken thigh with the ketjap manis, well.", dutch.Steps[0].Text);
        Assert.Equal("[nl] Cook the rice with the onion and the salt.", dutch.Steps[1].Text);
    }

    [Fact]
    public async Task Sweep_ADutchRecipe_GivesAnEnglishCopy_AndTheListCarriesBothNames()
    {
        var recipe = await PublishAsync(_author, Satay("Kip saté met rijst", "nl"));
        await SweepAsync();

        var read = await GetAsync(_reader, recipe.Id);
        var listed = Assert.Single(await ListAsync(_reader));

        Assert.Null(read.Translated!.Dutch);
        Assert.Equal("[en] Kip saté met rijst", read.Translated.English!.Name);
        Assert.Equal(("nl", "[en] Kip saté met rijst"), (listed.Language, listed.TranslatedName));
        Assert.Equal("Kip saté met rijst", listed.NameIn("nl"));
        Assert.Equal("[en] Kip saté met rijst", listed.NameIn("en"));
    }

    [Fact]
    public async Task Sweep_ARecipeWithNoLanguage_WaitsForItsNextSave()
    {
        var recipe = await PublishAsync(_author, Satay(language: null));

        await SweepAsync();

        Assert.Empty(_fake.Calls);
        Assert.Null((await GetAsync(_reader, recipe.Id)).Translated);

        await SaveAsync(_author, recipe.Id, Satay(language: "en") with { Version = recipe.Version });
        await SweepAsync();

        Assert.Single(_fake.Calls);
        Assert.Equal("[nl] Chicken satay with rice", (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!.Name);
    }

    [Fact]
    public async Task Sweep_WhenTheAuthorChangesTheLanguage_TranslatesEveryTextAgainTheOtherWayRound()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();

        await SaveAsync(_author, recipe.Id, Satay(language: "nl") with { Version = recipe.Version });
        await SweepAsync();

        var translated = (await GetAsync(_reader, recipe.Id)).Translated!;
        Assert.Null(translated.Dutch);
        Assert.Equal("[en] Chicken satay with rice", translated.English!.Name);
        Assert.Equal("[en] Mix the chicken thigh with the ketjap manis.", translated.English.Steps[0].Text);
        Assert.Equal(TextLanguage.Dutch, _fake.Calls[1].From);
        Assert.Equal(_fake.Calls[1].Texts.Count, _fake.Calls[0].Texts.Count);
    }

    [Fact]
    public async Task Sweep_ProviderFailure_LeavesTheOriginalLogsTheCauseAndTriesAgainLater()
    {
        var recipe = await PublishAsync(_author);
        _fake.Fail = TranslationFailure.CreditUsedUp;

        var finished = await SweepAsync();

        Assert.False(finished);
        Assert.Null((await GetAsync(_reader, recipe.Id)).Translated);
        Assert.Contains(_app.Logs.Lines, line => line.Contains("CreditUsedUp", StringComparison.Ordinal) && line.StartsWith("Warning", StringComparison.Ordinal));

        // A recipe that failed waits an hour: an immediate sweep makes no call, and a sweep an hour later tries again.
        _fake.Fail = null;
        Assert.True(await SweepAsync());
        Assert.Single(_fake.Calls);
        await TheTriedTimeWasHoursAgoAsync();
        Assert.True(await SweepAsync());
        Assert.NotNull((await GetAsync(_reader, recipe.Id)).Translated);
    }

    [Fact]
    public async Task Sweep_AfterAFailureAndASave_TriesAtOnce()
    {
        var recipe = await PublishAsync(_author);
        _fake.Fail = TranslationFailure.Unavailable;
        await SweepAsync();

        _fake.Fail = null;
        await SaveAsync(_author, recipe.Id, Satay("Peanut chicken satay") with { Version = recipe.Version });
        await SweepAsync();

        Assert.Equal("[nl] Peanut chicken satay", (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!.Name);
    }

    [Fact]
    public async Task Sweep_ATextTheAnswerLeftOut_IsAskedForAtALaterSweep()
    {
        var recipe = await PublishAsync(_author);
        _fake.LeaveOut.Add("step:0");

        await SweepAsync();

        var first = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("[nl] Chicken satay with rice", first.Name);
        Assert.Equal("Mix the chicken thigh with the ketjap manis.", first.Steps[0].Text);
        Assert.Contains(_app.Logs.Lines, line => line.Contains("left 1 texts untranslated", StringComparison.Ordinal));

        _fake.LeaveOut.Clear();
        await TheTriedTimeWasHoursAgoAsync();
        await SweepAsync();

        Assert.Equal(new[] { "step:0" }, _fake.Calls[1].Texts.Keys);
        Assert.Equal("[nl] Mix the chicken thigh with the ketjap manis.", (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!.Steps[0].Text);
    }

    [Fact]
    public async Task Sweep_WhenTheLanguageChangesWhileTheProviderWorks_StoresNothingFromThatCall()
    {
        var recipe = await PublishAsync(_author);
        _fake.DuringCall = async () =>
        {
            _fake.DuringCall = null;
            await SaveAsync(_author, recipe.Id, Satay(language: "nl") with { Version = recipe.Version });
        };

        await SweepAsync();
        Assert.Null((await GetAsync(_reader, recipe.Id)).Translated);

        await SweepAsync();
        var translated = (await GetAsync(_reader, recipe.Id)).Translated!;
        Assert.Null(translated.Dutch);
        Assert.Equal("[en] Chicken satay with rice", translated.English!.Name);
        Assert.Equal(TextLanguage.Dutch, _fake.Calls[1].From);
    }

    [Fact]
    public async Task Sweep_AMachineAnswerWithAnInvisibleCharacter_IsStoredWithoutIt()
    {
        var zeroWidthSpace = ((char)0x200B).ToString();
        _fake.Known["Chicken satay with rice"] = $"Kippen{zeroWidthSpace}saté met rijst";
        _fake.Known["Mix the chicken thigh with the ketjap manis."] = $"Meng de kip{zeroWidthSpace}\nmet de ketjap.";
        var recipe = await PublishAsync(_author);

        await SweepAsync();

        var translated = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("Kippensaté met rijst", translated.Name);
        Assert.Equal("Meng de kip\nmet de ketjap.", translated.Steps[0].Text);
    }

    [Fact]
    public async Task Sweep_AMachineAnswerWithALineBreak_KeepsItOnlyWhereTheEditorAllowsOne()
    {
        _fake.Known["Chicken satay with rice"] = "Kippensaté\nmet rijst";
        _fake.Known["Mix the chicken thigh with the ketjap manis."] = "Meng de kip\nmet de ketjap.";
        var recipe = await PublishAsync(_author);

        await SweepAsync();

        var translated = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("Kippensaté met rijst", translated.Name);
        Assert.Equal("Meng de kip\nmet de ketjap.", translated.Steps[0].Text);
    }

    private async Task TheTriedTimeWasHoursAgoAsync() =>
        await _app.WithDatabaseAsync(async database =>
        {
            var longAgo = (DateTime?)DateTime.UtcNow.AddHours(-2);
            await database.Recipes.ExecuteUpdateAsync(set => set.SetProperty(r => r.TranslationTriedAt, longAgo), Token);
            await database.Contributions.ExecuteUpdateAsync(set => set.SetProperty(c => c.TranslationTriedAt, longAgo), Token);
            return 0;
        });

    [Fact]
    public async Task Sweep_ABadAnswerForOneRecipe_GoesOnWithTheNext()
    {
        await PublishAsync(_author);
        await PublishAsync(_author, Satay("Second satay"));
        _fake.Fail = TranslationFailure.BadAnswer;

        var finished = await SweepAsync();

        Assert.True(finished);
        Assert.Equal(2, _fake.Calls.Count);
    }

    [Fact]
    public async Task Sweep_AtTheDailyCap_StopsUntilTomorrow()
    {
        await using var app = new AppFactory { Translator = _fake, Settings = new Dictionary<string, string?> { ["Translation:DailyCap"] = "1" } };
        await app.MigrateDatabaseAsync(Token);
        var author = app.CreateClientFor(ShareKit.Cook);
        var first = await PublishAsync(author);
        var second = await PublishAsync(author, Satay("Second satay"));

        await using var scope = app.Services.CreateAsyncScope();
        var finished = await scope.ServiceProvider.GetRequiredService<TranslationOrchestrator>().SweepAsync(Token);

        Assert.False(finished);
        Assert.Single(_fake.Calls);
        Assert.NotNull((await GetAsync(author, first.Id)).Translated);
        Assert.Null((await GetAsync(author, second.Id)).Translated);
        Assert.Contains(app.Logs.Lines, line => line.Contains("daily cap", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sweep_LogsTheTokenCountsAndNeverTheRecipeText()
    {
        await PublishAsync(_author);

        await SweepAsync();

        var lines = _app.Logs.Lines;
        Assert.Contains(lines, line => line.Contains("InputTokens=120", StringComparison.Ordinal) && line.Contains("OutputTokens=80", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("Chicken satay", StringComparison.Ordinal) || line.Contains("Kipsat", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sweep_AMemberAddedIngredient_GetsTheOtherLanguagesName_AndAPersonsNameIsKept()
    {
        var save = Satay();
        save = save with
        {
            Ingredients = [.. save.Ingredients, new RecipeIngredientSave(1m, Unit.Tablespoon, null, "dragon fruit powder", "en", null, null, false)],
            Steps = [.. save.Steps, new RecipeStep("Stir in the dragon fruit powder.", null, false)],
        };
        var recipe = await PublishAsync(_author, save);

        await SweepAsync();

        Assert.Equal("dragon fruit powder", Assert.Single(_fake.Calls[1].Names).Name);
        var named = await _app.WithDatabaseAsync(database => database.Ingredients.SingleAsync(i => i.NameEn == "dragon fruit powder", Token));
        Assert.Equal(("[nl] dragon fruit powder", true), (named.NameNl, named.MachineNameLanguage == "nl"));
        Assert.Equal(TextNormalizer.Normalize("[nl] dragon fruit powder"), named.NameNlNormalized);

        // A person gave it another Dutch name: an edit does not ask for a name again, and never replaces theirs.
        await _app.WithDatabaseAsync(async database =>
        {
            await database.Ingredients.Where(i => i.Id == named.Id).ExecuteUpdateAsync(set => set.SetProperty(i => i.NameNl, "drakenfruitpoeder"), Token);
            return 0;
        });
        await SaveAsync(_author, recipe.Id, save with { Version = recipe.Version, Name = "Chicken satay, again" });
        await SweepAsync();

        Assert.Equal(3, _fake.Calls.Count);
        Assert.Empty(_fake.Calls[2].Names);
        var kept = await _app.WithDatabaseAsync(database => database.Ingredients.SingleAsync(i => i.Id == named.Id, Token));
        Assert.Equal("drakenfruitpoeder", kept.NameNl);
    }

    [Fact]
    public async Task Sweep_AMachineIngredientNameWithALineBreak_IsStoredOnOneLine()
    {
        _fake.Known["dragon fruit powder"] = "drakenfruit\npoeder";
        var save = Satay();
        save = save with
        {
            Ingredients = [.. save.Ingredients, new RecipeIngredientSave(1m, Unit.Tablespoon, null, "dragon fruit powder", "en", null, null, false)],
            Steps = [.. save.Steps, new RecipeStep("Stir in the dragon fruit powder.", null, false)],
        };
        await PublishAsync(_author, save);

        await SweepAsync();

        var named = await _app.WithDatabaseAsync(database => database.Ingredients.SingleAsync(i => i.NameEn == "dragon fruit powder", Token));
        Assert.Equal("drakenfruit poeder", named.NameNl);
    }

    [Fact]
    public async Task Search_FindsARecipeByItsTranslatedName_AndNotByTheOldOneAfterARename()
    {
        _fake.Known["Chicken satay with rice"] = "Kippensaté met rijst";
        var recipe = await PublishAsync(_author);
        Assert.Empty(await ListAsync(_reader, "rijst"));

        await SweepAsync();
        Assert.Single(await ListAsync(_reader, "rijst"));

        await SaveAsync(_author, recipe.Id, Satay("Peanut chicken") with { Version = recipe.Version });
        Assert.Empty(await ListAsync(_reader, "rijst"));
        Assert.Single(await ListAsync(_reader, "peanut"));
    }

    [Fact]
    public async Task Sweep_AContributedVariationInAnotherLanguage_IsTranslatedForTheOtherReaders()
    {
        var recipe = await PublishAsync(_author);
        var bo = _app.CreateClientFor(Contributor);
        var save = new ContributedVariationSave(
            recipe.Version,
            "Extra pittig",
            [new(VariationChangeKind.Add, null, new RecipeIngredientSave(1m, Unit.Piece, null, "chilipeper", "nl", null, "fijngesneden", false))],
            [new RecipeVariationStep("Voeg de chilipeper toe.", null, false, null, 1)],
            Language: "nl");
        var added = await bo.PostAsync(RecipePaths.Variations(recipe.Id), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<TranslationOrchestrator>().SweepAsync(Token));
        }

        var translated = (await GetAsync(_reader, recipe.Id)).Translated!;
        // A Dutch reader: the English recipe translated, the Dutch variation as written.
        Assert.Equal("[nl] Chicken satay with rice", translated.Dutch!.Name);
        Assert.Equal("Extra pittig", translated.Dutch.ContributedVariations[0].Variation.Name);
        // An English reader: the recipe as written, the Dutch variation translated.
        Assert.Equal("Chicken satay with rice", translated.English!.Name);
        Assert.Equal("[en] Extra pittig", translated.English.ContributedVariations[0].Variation.Name);
        Assert.Equal("[en] Voeg de chilipeper toe.", translated.English.ContributedVariations[0].Variation.Steps[0].Text);
        Assert.Equal("[en] fijngesneden", translated.English.ContributedVariations[0].Variation.Changes[0].To!.Note);
    }

    [Fact]
    public async Task SharePage_ForAReaderInTheOtherLanguage_ShowsTheTranslationWithAWayToTheOriginal()
    {
        var recipe = await PublishAsync(_author);
        var link = await _author.MakeLinkAsync(recipe.Id);
        await SweepAsync();
        var path = ShareKit.PathOf(link);

        var dutch = await _app.Visitor("nl").GetStringAsync(new Uri(path, UriKind.Relative), Token);
        var original = await _app.Visitor("nl").GetStringAsync(new Uri(path + "?original=1", UriKind.Relative), Token);
        var english = await _app.Visitor("en").GetStringAsync(new Uri(path, UriKind.Relative), Token);

        Assert.Contains("<h1>[nl] Chicken satay with rice</h1>", dutch, StringComparison.Ordinal);
        Assert.Contains("Automatisch vertaald", dutch, StringComparison.Ordinal);
        Assert.Contains("href=\"?original=1\">Origineel tonen</a>", dutch, StringComparison.Ordinal);
        Assert.Contains("<h1 lang=\"en\">Chicken satay with rice</h1>", original, StringComparison.Ordinal);
        Assert.Contains("Originele tekst", original, StringComparison.Ordinal);
        Assert.Contains($"href=\"{path}\">Vertaling tonen</a>", original, StringComparison.Ordinal);
        Assert.Contains("<h1>Chicken satay with rice</h1>", english, StringComparison.Ordinal);
        Assert.DoesNotContain("translat", english, StringComparison.OrdinalIgnoreCase);

        // WCAG 3.1.2: the English original in a Dutch page says it is English; the translation and an English reader's page do not.
        Assert.Contains("<span lang=\"en\">Mix the chicken thigh", original, StringComparison.Ordinal);
        Assert.Contains("<span class=\"note\" lang=\"en\">in cubes</span>", original, StringComparison.Ordinal);
        Assert.Contains("<p class=\"description\" lang=\"en\">", original, StringComparison.Ordinal);
        Assert.Equal(1, dutch.Split("lang=\"").Length - 1);
        Assert.Equal(1, english.Split("lang=\"").Length - 1);
    }

    // "Show original" also takes the ingredient names and units back, and so does the page before its translation is there.
    [Theory]
    [InlineData("nl", "en", "kippendijen", "3 el", "3 tbsp")]
    [InlineData("en", "nl", "chicken thighs", "3 tbsp", "3 el")]
    public async Task SharePage_OfTheOriginalInTheOtherLanguage_WritesTheLinesInTheRecipesLanguage(string written, string reader, string name, string amount, string readersAmount)
    {
        var recipe = await PublishAsync(_author, Satay(language: written));
        var link = await _author.MakeLinkAsync(recipe.Id);
        var path = ShareKit.PathOf(link);

        var untranslated = await _app.Visitor(reader).GetStringAsync(new Uri(path, UriKind.Relative), Token);
        await SweepAsync();
        var original = await _app.Visitor(reader).GetStringAsync(new Uri(path + "?original=1", UriKind.Relative), Token);
        var translated = await _app.Visitor(reader).GetStringAsync(new Uri(path, UriKind.Relative), Token);

        foreach (var page in new[] { untranslated, original })
        {
            Assert.Contains($"<strong class=\"amount\" lang=\"{written}\">{amount}</strong>", page, StringComparison.Ordinal);
            Assert.Contains($"<span lang=\"{written}\">{name}</span>", page, StringComparison.Ordinal);
        }

        Assert.Contains($"<strong class=\"amount\">{readersAmount}</strong>", translated, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SharePage_WithTheAuthorSwitchOff_NamesNoAuthorInTheTranslation()
    {
        var recipe = await PublishAsync(_author);
        var link = await _author.MakeLinkAsync(recipe.Id, showAuthor: false);
        await SweepAsync();

        var dutch = await _app.Visitor("nl").GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        Assert.Contains("[nl] Chicken satay with rice", dutch, StringComparison.Ordinal);
        Assert.DoesNotContain(ShareKit.Cook, dutch, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Get_ForAReaderWhoPinnedARecipe_KeepsThePinInTheTranslatedCopies()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _reader.PutAsync(RecipePaths.Pin(recipe.Id), null, Token)).StatusCode);

        var read = await GetAsync(_reader, recipe.Id);

        Assert.True(read.IsPinned);
        Assert.True(read.Translated!.Dutch!.IsPinned);
    }

    [Fact]
    public async Task Save_WhenAContributedVariationChangesLanguage_DeletesItsTranslations()
    {
        var recipe = await PublishAsync(_author);
        var bo = _app.CreateClientFor(Contributor);
        var save = new ContributedVariationSave(
            recipe.Version,
            "Extra pittig",
            [new(VariationChangeKind.Add, null, new RecipeIngredientSave(1m, Unit.Piece, null, "chilipeper", "nl", null, null, false))],
            [new RecipeVariationStep("Voeg de chilipeper toe.", null, false, null, 1)],
            Language: "nl");
        var added = await bo.PostAsync(RecipePaths.Variations(recipe.Id), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);
        var variation = (await added.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ContributedVariation, Token))!;
        await SweepAsync();
        Assert.True(await _app.WithDatabaseAsync(database => database.TextTranslations.AnyAsync(t => t.ContributionId == variation.Id, Token)));

        var again = await bo.PutAsync(
            RecipePaths.Variation(recipe.Id, variation.Id),
            JsonContent.Create(save with { Language = "en", Version = recipe.Version }, RSipeJsonContext.Default.ContributedVariationSave),
            Token);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.False(await _app.WithDatabaseAsync(database => database.TextTranslations.AnyAsync(t => t.ContributionId == variation.Id, Token)));
    }

    [Fact]
    public async Task Save_WhenTheRecipeChangesLanguage_DeletesTheTranslationsOfAVariationWithoutItsOwn()
    {
        var recipe = await PublishAsync(_author);
        var bo = _app.CreateClientFor(Contributor);
        var save = new ContributedVariationSave(
            recipe.Version,
            "Extra pittig",
            [new(VariationChangeKind.Add, null, new RecipeIngredientSave(1m, Unit.Piece, null, "chilipeper", "nl", null, null, false))],
            [new RecipeVariationStep("Voeg de chilipeper toe.", null, false, null, 1)]);
        var added = await bo.PostAsync(RecipePaths.Variations(recipe.Id), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);
        var variation = (await added.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ContributedVariation, Token))!;
        await _app.WithDatabaseAsync(database => database.Contributions.Where(c => c.Id == variation.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.Language, (string?)null), Token));
        await SweepAsync();
        Assert.True(await _app.WithDatabaseAsync(database => database.TextTranslations.AnyAsync(t => t.ContributionId == variation.Id, Token)));

        await SaveAsync(_author, recipe.Id, Satay(language: "nl") with { Version = recipe.Version });

        Assert.False(await _app.WithDatabaseAsync(database => database.TextTranslations.AnyAsync(t => t.ContributionId == variation.Id, Token)));
        Assert.Null(await _app.WithDatabaseAsync(database => database.Contributions.Where(c => c.Id == variation.Id).Select(c => c.TranslatedFor).SingleAsync(Token)));
    }

    [Fact]
    public async Task Save_AfterTheLanguageIsCorrected_MovesTheMemberNameAndReplacesTheMachineName()
    {
        // Written in Dutch, saved as English: "kip" sits in the English slot, and the sweep adds a machine Dutch name next to it.
        var save = Satay() with
        {
            Ingredients = [.. Satay().Ingredients, new RecipeIngredientSave(1m, Unit.Piece, null, "kip", "en", null, null, false)],
            Steps = [.. Satay().Steps, new RecipeStep("Add the kip.", null, false)],
        };
        var recipe = await PublishAsync(_author, save);
        await SweepAsync();
        var line = recipe.Ingredients[^1];
        var before = await _app.WithDatabaseAsync(database => database.Ingredients.SingleAsync(i => i.NameEn == "kip", Token));
        Assert.Equal(("[nl] kip", "nl"), (before.NameNl, before.MachineNameLanguage));

        var corrected = save with
        {
            Language = "nl",
            Version = recipe.Version,
            Ingredients = [.. save.Ingredients.SkipLast(1), new RecipeIngredientSave(1m, Unit.Piece, line.Ingredient.Id, null, null, null, null, false)],
        };
        await SaveAsync(_author, recipe.Id, corrected);

        var after = await _app.WithDatabaseAsync(database => database.Ingredients.SingleAsync(i => i.Id == before.Id, Token));
        Assert.Equal(("kip", null, null), (after.NameNl, after.NameEn, after.MachineNameLanguage));
    }

    [Fact]
    public void Budget_StartsAgainAtTheNextUtcDay()
    {
        var clock = new TestClock();
        // A minute before midnight UTC, so the next call is on the next day.
        clock.Advance(TimeSpan.FromDays(1) - clock.GetUtcNow().TimeOfDay - TimeSpan.FromMinutes(1));
        Assert.Equal(new TimeSpan(23, 59, 0), clock.GetUtcNow().TimeOfDay);
        var budget = new TranslationBudget(clock, Microsoft.Extensions.Options.Options.Create(new TranslationOptions { DailyCap = 3, AuthorDailyCap = 2 }));

        Assert.Equal(TranslationAllowance.Taken, budget.TryTake(1));
        Assert.Equal(TranslationAllowance.Taken, budget.TryTake(1));
        Assert.Equal(TranslationAllowance.AuthorUsedUp, budget.TryTake(1));
        Assert.Equal(TranslationAllowance.Taken, budget.TryTake(2));
        Assert.Equal(TranslationAllowance.DayUsedUp, budget.TryTake(2));
        clock.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal(TranslationAllowance.Taken, budget.TryTake(1));
    }

    [Fact]
    public async Task Sweep_AnAuthorAtTheirCap_DoesNotStopTheOthers()
    {
        await using var app = new AppFactory { Translator = _fake, Settings = new Dictionary<string, string?> { ["Translation:AuthorDailyCap"] = "1" } };
        await app.MigrateDatabaseAsync(Token);
        var author = app.CreateClientFor(ShareKit.Cook);
        var other = app.CreateClientFor(Contributor);
        var first = await PublishAsync(author);
        var second = await PublishAsync(author, Satay("Second satay"));
        var theirs = await PublishAsync(other, Satay("Third satay"));

        await using var scope = app.Services.CreateAsyncScope();
        var finished = await scope.ServiceProvider.GetRequiredService<TranslationOrchestrator>().SweepAsync(Token);

        Assert.True(finished);
        Assert.Equal(2, _fake.Calls.Count);
        Assert.NotNull((await GetAsync(author, first.Id)).Translated);
        Assert.Null((await GetAsync(author, second.Id)).Translated);
        Assert.NotNull((await GetAsync(other, theirs.Id)).Translated);
        Assert.Contains(app.Logs.Lines, line => line.Contains("its author is at the daily cap", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sweep_ARecipeLongerThanOneCall_SendsTheRestInTheNextSweep()
    {
        var save = Satay();
        // Publishing needs the steps that name the ingredients, so the long ones come after them.
        save = save with { Steps = [.. save.Steps, .. Enumerable.Range(2, 16).Select(index => new RecipeStep($"Step {index} " + new string('a', 1980), null, false))] };
        var recipe = await PublishAsync(_author, save);

        Assert.True(await SweepAsync());

        var first = Assert.Single(_fake.Calls);
        Assert.InRange(first.Texts.Values.Sum(text => text.Length), 1, TranslationOrchestrator.CharactersPerCall);
        Assert.DoesNotContain("step:17", first.Texts.Keys);

        await SweepAsync();

        Assert.Contains("step:17", _fake.Calls[1].Texts.Keys);
        Assert.Empty(_fake.Calls[1].Texts.Keys.Intersect(first.Texts.Keys));
        Assert.StartsWith("[nl] Step 17", (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!.Steps[17].Text, StringComparison.Ordinal);
        await SweepAsync();
        Assert.Equal(2, _fake.Calls.Count);
    }

    // The satay with an ingredient of its own, which has one name only.
    private static RecipeSave SatayWithDragonFruit()
    {
        var save = Satay();
        return save with
        {
            Ingredients = [.. save.Ingredients, new RecipeIngredientSave(1m, Unit.Tablespoon, null, "dragon fruit powder", "en", null, null, false)],
            Steps = [.. save.Steps, new RecipeStep("Stir in the dragon fruit powder.", null, false)],
        };
    }

    [Fact]
    public async Task Sweep_IngredientNames_GoInACallOfTheirOwn_WithoutRecipeText()
    {
        await PublishAsync(_author, SatayWithDragonFruit());

        await SweepAsync();

        Assert.Equal(2, _fake.Calls.Count);
        Assert.Empty(_fake.Calls[0].Names);
        Assert.NotEmpty(_fake.Calls[0].Texts);
        Assert.Equal("dragon fruit powder", Assert.Single(_fake.Calls[1].Names).Name);
        Assert.Empty(_fake.Calls[1].Texts);
        Assert.Empty(_fake.Calls[1].Glossary);
    }

    [Theory]
    [InlineData("Kipsaté, bel 06 12345678")]
    [InlineData("Kipsaté van www.example.com")]
    [InlineData("Kipsaté, mail kok@example.com")]
    [InlineData("Kipsaté, kijk op bit\u200B.ly/abc")]
    public async Task Sweep_ATranslationWithContactDetails_KeepsTheOriginal_AndAsksNoMore(string answer)
    {
        _fake.Known["Chicken satay with rice"] = answer;
        var recipe = await PublishAsync(_author);

        await SweepAsync();

        var translated = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("Chicken satay with rice", translated.Name);
        Assert.StartsWith("[nl] ", translated.Steps[0].Text, StringComparison.Ordinal);
        var calls = _fake.Calls.Count;
        await TheTriedTimeWasHoursAgoAsync();
        await SweepAsync();
        Assert.Equal(calls, _fake.Calls.Count);
    }

    [Fact]
    public async Task Sweep_AnIngredientNameWithContactDetails_KeepsTheOriginal()
    {
        _fake.Known["dragon fruit powder"] = "poeder, bel 06 12345678";
        await PublishAsync(_author, SatayWithDragonFruit());

        await SweepAsync();

        var named = await _app.WithDatabaseAsync(database => database.Ingredients.SingleAsync(i => i.NameEn == "dragon fruit powder", Token));
        Assert.Equal(("dragon fruit powder", "nl"), (named.NameNl, named.MachineNameLanguage));
    }

    [Fact]
    public async Task Start_InDevelopmentWithoutAKey_ChecksEveryService_HasNoTranslatorAndWarnsToSetMistralApiKey()
    {
        // Development checks that every service can be built when the host starts.
        await using var app = new AppFactory { EnvironmentName = "Development" };
        await app.MigrateDatabaseAsync(Token);

        using var response = await app.CreateClient().GetAsync(new Uri("/api/v1/health", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(app.Services.GetService<ITranslator>());
        // The warning is the operator's pointer to the setting that turns translation and AI import on.
        Assert.Contains(app.Logs.Lines, line => line.StartsWith("Warning", StringComparison.Ordinal) && line.Contains("Mistral__ApiKey", StringComparison.Ordinal));
    }
}
