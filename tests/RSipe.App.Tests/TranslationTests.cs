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
        var recipe = await ShareKit.CreatePublishedAsync(_author);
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
        Assert.Equal(TextLanguage.English, await LanguageOfAsync(recipe.Id));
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
        await ShareKit.CreatePublishedAsync(_author);
        await SweepAsync();

        await SweepAsync();

        Assert.Single(_fake.Calls);
    }

    [Fact]
    public async Task Sweep_AfterAnEdit_TranslatesOnlyTheTextThatChanged()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        await SweepAsync();
        var save = ShareKit.Satay() with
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
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        await SweepAsync();

        await SaveAsync(_author, recipe.Id, ShareKit.Satay() with { Version = recipe.Version, Steps = [recipe.Steps[1], recipe.Steps[0]] });
        await SweepAsync();

        Assert.Single(_fake.Calls);
        var dutch = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("[nl] Cook the rice with the onion and the salt.", dutch.Steps[0].Text);
        Assert.Equal("[nl] Mix the chicken thigh with the ketjap manis.", dutch.Steps[1].Text);
    }

    [Fact]
    public async Task Get_BeforeTheSweepCatchesUpWithAnEdit_ShowsTheOriginalForTheTextThatChanged()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        await SweepAsync();

        await SaveAsync(_author, recipe.Id, ShareKit.Satay() with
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
        _fake.Language = TextLanguage.Dutch;
        var recipe = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Kip saté met rijst"));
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
    public async Task Sweep_ARecipeInAnotherLanguage_GetsNoTranslationAndIsNotAskedAgain()
    {
        _fake.Language = TextLanguage.Other;
        var recipe = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Hühnchen-Satay"));

        await SweepAsync();
        await SweepAsync();

        Assert.Null((await GetAsync(_reader, recipe.Id)).Translated);
        Assert.Single(_fake.Calls);
        Assert.Equal(TextLanguage.Other, await LanguageOfAsync(recipe.Id));
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.TextTranslations.CountAsync(Token)));
    }

    [Fact]
    public async Task Sweep_WhenTheLanguageTurnsOutToBeAnother_TranslatesEveryTextAgain()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        await SweepAsync();
        _fake.Language = TextLanguage.Dutch;

        await SaveAsync(_author, recipe.Id, ShareKit.Satay() with
        {
            Version = recipe.Version,
            Steps = [recipe.Steps[0], new RecipeStep("Kook de rijst met de onion en de salt.", 12, false)],
        });
        await SweepAsync();

        var translated = (await GetAsync(_reader, recipe.Id)).Translated!;
        Assert.Null(translated.Dutch);
        Assert.Equal("[en] Chicken satay with rice", translated.English!.Name);
        Assert.Equal("[en] Mix the chicken thigh with the ketjap manis.", translated.English.Steps[0].Text);
        Assert.Equal(TextLanguage.Dutch, await LanguageOfAsync(recipe.Id));
    }

    [Fact]
    public async Task Sweep_ProviderFailure_LeavesTheOriginalLogsTheCauseAndTriesAgainLater()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        _fake.Fail = TranslationFailure.CreditUsedUp;

        var finished = await SweepAsync();

        Assert.False(finished);
        Assert.Null((await GetAsync(_reader, recipe.Id)).Translated);
        Assert.Contains(_app.Logs.Lines, line => line.Contains("CreditUsedUp", StringComparison.Ordinal) && line.StartsWith("Warning", StringComparison.Ordinal));

        _fake.Fail = null;
        Assert.True(await SweepAsync());
        Assert.NotNull((await GetAsync(_reader, recipe.Id)).Translated);
    }

    [Fact]
    public async Task Sweep_ABadAnswerForOneRecipe_GoesOnWithTheNext()
    {
        await ShareKit.CreatePublishedAsync(_author);
        await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Second satay"));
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
        var first = await ShareKit.CreatePublishedAsync(author);
        var second = await ShareKit.CreatePublishedAsync(author, ShareKit.Satay("Second satay"));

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
        await ShareKit.CreatePublishedAsync(_author);

        await SweepAsync();

        var lines = _app.Logs.Lines;
        Assert.Contains(lines, line => line.Contains("InputTokens=120", StringComparison.Ordinal) && line.Contains("OutputTokens=80", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("Chicken satay", StringComparison.Ordinal) || line.Contains("Kipsat", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sweep_AMemberAddedIngredient_GetsTheOtherLanguagesName_AndAPersonsNameIsKept()
    {
        var save = ShareKit.Satay();
        save = save with
        {
            Ingredients = [.. save.Ingredients, new RecipeIngredientSave(1m, Unit.Tablespoon, null, "dragon fruit powder", "en", null, null, false)],
            Steps = [.. save.Steps, new RecipeStep("Stir in the dragon fruit powder.", null, false)],
        };
        var recipe = await ShareKit.CreatePublishedAsync(_author, save);

        await SweepAsync();

        Assert.Equal("dragon fruit powder", Assert.Single(_fake.Calls[0].Names).Name);
        var named = await _app.WithDatabaseAsync(database => database.Ingredients.SingleAsync(i => i.NameEn == "dragon fruit powder", Token));
        Assert.Equal(("[nl] dragon fruit powder", true), (named.NameNl, named.MachineName));
        Assert.Equal(TextNormalizer.Normalize("[nl] dragon fruit powder"), named.NameNlNormalized);

        // A person gave it another Dutch name: an edit does not ask for a name again, and never replaces theirs.
        await _app.WithDatabaseAsync(async database =>
        {
            await database.Ingredients.Where(i => i.Id == named.Id).ExecuteUpdateAsync(set => set.SetProperty(i => i.NameNl, "drakenfruitpoeder"), Token);
            return 0;
        });
        await SaveAsync(_author, recipe.Id, save with { Version = recipe.Version, Name = "Chicken satay, again" });
        await SweepAsync();

        Assert.Empty(_fake.Calls[1].Names);
        var kept = await _app.WithDatabaseAsync(database => database.Ingredients.SingleAsync(i => i.Id == named.Id, Token));
        Assert.Equal("drakenfruitpoeder", kept.NameNl);
    }

    [Fact]
    public async Task Search_FindsARecipeByItsTranslatedName_AndNotByTheOldOneAfterARename()
    {
        _fake.Known["Chicken satay with rice"] = "Kippensaté met rijst";
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        Assert.Empty(await ListAsync(_reader, "rijst"));

        await SweepAsync();
        Assert.Single(await ListAsync(_reader, "rijst"));

        await SaveAsync(_author, recipe.Id, ShareKit.Satay("Peanut chicken") with { Version = recipe.Version });
        Assert.Empty(await ListAsync(_reader, "rijst"));
        Assert.Single(await ListAsync(_reader, "peanut"));
    }

    [Fact]
    public async Task Sweep_AContributedVariationInAnotherLanguage_IsTranslatedForTheOtherReaders()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var bo = _app.CreateClientFor(Contributor);
        var save = new ContributedVariationSave(
            recipe.Version,
            "Extra pittig",
            [new(VariationChangeKind.Add, null, new RecipeIngredientSave(1m, Unit.Piece, null, "chilipeper", "nl", null, "fijngesneden", false))],
            [new RecipeVariationStep("Voeg de chilipeper toe.", null, false, null, 1)]);
        var added = await bo.PostAsync(RecipePaths.Variations(recipe.Id), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var orchestrator = scope.ServiceProvider.GetRequiredService<TranslationOrchestrator>();
            Assert.True(await orchestrator.TranslateRecipeAsync(recipe.Id, Token));
            _fake.Language = TextLanguage.Dutch;
            Assert.True(await orchestrator.SweepAsync(Token));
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
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var link = await _author.MakeLinkAsync(recipe.Id);
        await SweepAsync();
        var path = ShareKit.PathOf(link);

        var dutch = await _app.Visitor("nl").GetStringAsync(new Uri(path, UriKind.Relative), Token);
        var original = await _app.Visitor("nl").GetStringAsync(new Uri(path + "?original=1", UriKind.Relative), Token);
        var english = await _app.Visitor("en").GetStringAsync(new Uri(path, UriKind.Relative), Token);

        Assert.Contains("<h1>[nl] Chicken satay with rice</h1>", dutch, StringComparison.Ordinal);
        Assert.Contains("Automatisch vertaald", dutch, StringComparison.Ordinal);
        Assert.Contains("href=\"?original=1\">Toon origineel</a>", dutch, StringComparison.Ordinal);
        Assert.Contains("<h1>Chicken satay with rice</h1>", original, StringComparison.Ordinal);
        Assert.Contains("Originele tekst", original, StringComparison.Ordinal);
        Assert.Contains($"href=\"{path}\">Toon vertaling</a>", original, StringComparison.Ordinal);
        Assert.Contains("<h1>Chicken satay with rice</h1>", english, StringComparison.Ordinal);
        Assert.DoesNotContain("translat", english, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Start_InDevelopmentWithoutAKey_ChecksEveryServiceAndHasNoTranslator()
    {
        // Development checks that every service can be built when the host starts.
        await using var app = new AppFactory { EnvironmentName = "Development" };
        await app.MigrateDatabaseAsync(Token);

        using var response = await app.CreateClient().GetAsync(new Uri("/api/v1/health", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(app.Services.GetService<ITranslator>());
    }

    private Task<TextLanguage?> LanguageOfAsync(int recipeId) =>
        _app.WithDatabaseAsync(database => database.Recipes.Where(r => r.Id == recipeId).Select(r => r.Language).SingleAsync(Token));
}
