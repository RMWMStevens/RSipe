using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Hosting;
using RSipe.App.Tests.Support;
using RSipe.App.Translations;
using RSipe.Client.Components;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Translation;

namespace RSipe.App.Tests;

// A member's corrections of the machine translation: the page, the save, the credit, and what the sweep does with a correction.
public sealed class TranslationCorrectionTests : IAsyncLifetime
{
    private const string Reader = "Reader";
    private const string Second = "Sam";

    private readonly FakeTranslator _fake = new();
    private readonly AppFactory _app;
    private HttpClient _author = null!;
    private HttpClient _reader = null!;
    private HttpClient _second = null!;

    public TranslationCorrectionTests() => _app = new AppFactory { Translator = _fake };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _author = _app.CreateClientFor(ShareKit.Cook);
        _reader = _app.CreateClientFor(Reader);
        _second = _app.CreateClientFor(Second);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task<bool> SweepAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TranslationOrchestrator>().SweepAsync(Token);
    }

    private static RecipeSave Satay(string name = "Chicken satay with rice", string? language = "en") => ShareKit.Satay(name, language: language);

    // The satay recipe with one heading over three ingredient lines.
    private static RecipeSave HeadingRecipe() => Satay() with
    {
        Ingredients =
        [
            new RecipeIngredientSave(600m, Unit.Gram, null, "chicken thigh", "en", "For the sauce", null, false),
            new RecipeIngredientSave(3m, Unit.Tablespoon, null, "Ketjap manis", "nl", "For the sauce", null, false),
            new RecipeIngredientSave(1m, Unit.Piece, null, "onion", "en", "For the sauce", null, false),
            new RecipeIngredientSave(null, Unit.None, null, "salt", "en", null, "to taste", false),
        ],
    };

    private static Task<RecipeDetails> PublishAsync(HttpClient client, RecipeSave? save = null) => ShareKit.CreatePublishedAsync(client, save ?? Satay());

    private static async Task<RecipeDetails> GetAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(id), RSipeJsonContext.Default.RecipeDetails, Token))!;

    private static async Task<RecipeSummary[]> ListAsync(HttpClient client, string search) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipes + $"?q={search}", RSipeJsonContext.Default.RecipeSummaryArray, Token))!;

    private static async Task SaveAsync(HttpClient client, int id, RecipeSave save)
    {
        var response = await client.PutAsync(RecipePaths.Recipe(id), JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<TranslationCorrectionPage> PageAsync(HttpClient client, int id, string language) =>
        (await client.GetFromJsonAsync(RecipePaths.Translation(id, language), RSipeJsonContext.Default.TranslationCorrectionPage, Token))!;

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, int id, string language, TranslationCorrectionSave save) =>
        client.PutAsync(RecipePaths.Translation(id, language), JsonContent.Create(save, RSipeJsonContext.Default.TranslationCorrectionSave), Token);

    // A save of one changed text of the recipe itself, based on what the page showed.
    private static TranslationCorrectionSave SaveOf(CorrectionField field, string text) => new(
        [new TranslationCorrectionSaveOwner("recipe", [new TranslationCorrectionSaveField(field.Hash, field.Translation, text)])]);

    private static CorrectionField FieldOf(TranslationCorrectionPage page, string key) =>
        page.Owners.Single(owner => owner.Key == "recipe").Fields.Single(field => field.Key == key);

    [Fact]
    public async Task GetPage_WithoutATranslation_Answers404()
    {
        var draft = await ShareKit.CreateDraftAsync(_author);
        Assert.Equal(HttpStatusCode.NotFound, (await _reader.GetAsync(RecipePaths.Translation(draft.Id, "nl"), Token)).StatusCode);

        var recipe = await PublishAsync(_author);
        Assert.Equal(HttpStatusCode.NotFound, (await _reader.GetAsync(RecipePaths.Translation(recipe.Id, "nl"), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _reader.GetAsync(RecipePaths.Translation(recipe.Id, "de"), Token)).StatusCode);
    }

    [Fact]
    public async Task GetPage_ATranslatedRecipe_ListsEachText()
    {
        var recipe = await PublishAsync(_author);
        Assert.True(await SweepAsync());
        var page = await PageAsync(_reader, recipe.Id, "nl");
        Assert.Equal("en", page.SourceLanguage);
        Assert.Equal("nl", page.TargetLanguage);
        var owner = Assert.Single(page.Owners);
        Assert.Equal("recipe", owner.Key);
        Assert.Null(owner.Title);
        Assert.Contains(owner.Fields, field => field.Key == "name" && field.Original == "Chicken satay with rice" && field.Translation == "[nl] Chicken satay with rice");
        Assert.Contains(owner.Fields, field => field.Key == "description");
        Assert.Contains(owner.Fields, field => field.Key == "step:0");
        Assert.Contains(owner.Fields, field => field.Key == "line:2:section");
    }

    [Fact]
    public async Task Save_ShowsTheCorrectionToEveryMember_AndRaisesTheContentStampNotTheVersion()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var page = await PageAsync(_reader, recipe.Id, "nl");
        var before = await GetAsync(_reader, recipe.Id);

        var response = await PutAsync(_reader, recipe.Id, "nl", SaveOf(FieldOf(page, "name"), "Kippensate met rijst"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var read = await GetAsync(_second, recipe.Id);
        Assert.Equal("Kippensate met rijst", read.Translated!.Dutch!.Name);
        Assert.Equal(before.Version, read.Version);
        Assert.Equal(before.ContentStamp + 1, read.ContentStamp);
    }

    [Fact]
    public async Task Save_TheLastMemberGetsTheCredit_AndSavingTheMachineTextRemovesIt()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var name = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "name");

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(name, "Kippensate"))).StatusCode);
        var corrected = FieldOf(await PageAsync(_second, recipe.Id, "nl"), "name");
        Assert.Equal("Kippensate", corrected.Translation);
        Assert.Equal("[nl] Chicken satay with rice", corrected.MachineText);
        Assert.Equal(Reader, corrected.CorrectedBy);

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_second, recipe.Id, "nl", SaveOf(corrected, "Sate van kip"))).StatusCode);
        var again = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "name");
        Assert.Equal("Sate van kip", again.Translation);
        Assert.Equal(Second, again.CorrectedBy);
        Assert.Equal("[nl] Chicken satay with rice", again.MachineText);

        // Saving the machine's own text removes the correction and the credit.
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(again, "[nl] Chicken satay with rice"))).StatusCode);
        var removed = FieldOf(await PageAsync(_second, recipe.Id, "nl"), "name");
        Assert.Equal("[nl] Chicken satay with rice", removed.Translation);
        Assert.Null(removed.MachineText);
        Assert.Null(removed.CorrectedBy);
        Assert.Empty((await GetAsync(_reader, recipe.Id)).Translated!.DutchImprovedBy);
    }

    [Fact]
    public async Task Save_OneFieldForAHeadingOverThreeLines_ChangesAllItsPlaces()
    {
        var recipe = await PublishAsync(_author, HeadingRecipe());
        await SweepAsync();
        var page = await PageAsync(_reader, recipe.Id, "nl");
        var heading = Assert.Single(page.Owners.Single(owner => owner.Key == "recipe").Fields, field => field.Key.EndsWith(":section", StringComparison.Ordinal));
        Assert.Equal("line:0:section", heading.Key);

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(heading, "Voor de saus"))).StatusCode);

        await _app.WithDatabaseAsync(async database =>
        {
            var rows = (await database.TextTranslations.Where(row => row.RecipeId == recipe.Id).ToListAsync(Token))
                .Where(row => row.Key.EndsWith(":section", StringComparison.Ordinal)).ToList();
            Assert.Equal(3, rows.Count);
            Assert.All(rows, row => Assert.Equal("Voor de saus", row.Text));
            return 0;
        });
    }

    // The description and a line's note are the same text, so one field holds both. The note takes no line break.
    [Fact]
    public async Task Save_ALineBreakInATextThatIsAlsoANote_Answers400()
    {
        var recipe = await PublishAsync(_author, Satay() with { Description = "in cubes" });
        await SweepAsync();
        var field = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "description");
        Assert.False(field.LineBreaks);

        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(field, "in\nblokjes"))).StatusCode);
    }

    [Fact]
    public async Task Save_TheSameTextInTheRecipeAndAVariation_ChangesOnlyTheOneSaved()
    {
        const string Mix = "Mix the chicken thigh with the ketjap manis.";
        var recipe = await PublishAsync(_author, Satay() with
        {
            Variations = [new RecipeVariationSave("Extra spicy", [], [new RecipeVariationStep(Mix, null, false, null, 1)])],
        });
        await SweepAsync();
        var page = await PageAsync(_reader, recipe.Id, "nl");
        var variation = Assert.Single(page.Owners, owner => owner.Key == "v:0");
        var inVariation = Assert.Single(variation.Fields, field => field.Original == Mix);
        var save = new TranslationCorrectionSave(
            [new TranslationCorrectionSaveOwner("v:0", [new TranslationCorrectionSaveField(inVariation.Hash, inVariation.Translation, "Meng alles.")])]);

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", save)).StatusCode);

        var after = await PageAsync(_reader, recipe.Id, "nl");
        Assert.Equal("Meng alles.", Assert.Single(after.Owners.Single(owner => owner.Key == "v:0").Fields, field => field.Original == Mix).Translation);
        Assert.Equal($"[nl] {Mix}", FieldOf(after, "step:0").Translation);
    }

    [Fact]
    public async Task Save_ABrokenRule_Answers400AtItsField()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var name = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "name");

        foreach (var (text, rule) in new[]
        {
            ("", "Required"),
            ("See https://example.com", "LinkInText"),
            ("Mail cook@example.test", "EmailInText"),
            ("Call 0612345678", "PhoneInText"),
            ("Pea\nsoup", "ControlCharacters"),
            (new string('x', 2 * RecipeRules.NameMax + 1), "TooLong"),
        })
        {
            var response = await PutAsync(_reader, recipe.Id, "nl", SaveOf(name, text));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ValidationProblemBody, Token);
            var field = Assert.Single(problem!.Errors!.Keys);
            Assert.StartsWith("recipe:", field, StringComparison.Ordinal);
            Assert.Contains(rule, problem.Errors[field]);
        }

        // A line break in a step is allowed, and the save goes through.
        var step = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "step:0");
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(step, "Mix.\nCook."))).StatusCode);
    }

    [Fact]
    public async Task Save_AnotherMemberSavedFirst_Answers409AndChangesNothing()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var name = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "name");

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_second, recipe.Id, "nl", SaveOf(name, "Kippensate"))).StatusCode);
        var response = await PutAsync(_reader, recipe.Id, "nl", SaveOf(name, "Iets anders"));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Kippensate", (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!.Name);
    }

    [Fact]
    public async Task Save_TheOriginalChanged_Answers409()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var name = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "name");

        await SaveAsync(_author, recipe.Id, Satay("Peanut chicken") with { Version = recipe.Version });
        var response = await PutAsync(_reader, recipe.Id, "nl", SaveOf(name, "Iets anders"));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Save_ATextChangedBeforeTheSweepRan_Answers409()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var name = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "name");
        // The old name's row is still stored until the next sweep.
        await SaveAsync(_author, recipe.Id, Satay("Peanut chicken") with { Version = recipe.Version });
        var description = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "description");
        await SaveAsync(_author, recipe.Id, Satay("Peanut chicken") with { Version = recipe.Version + 1, Description = "Another description" });

        Assert.Equal(HttpStatusCode.Conflict, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(description, "Te laat"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(name, "Te laat"))).StatusCode);
    }

    [Fact]
    public async Task Save_AVariationThatIsGone_Answers409()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();

        var gone = new TranslationCorrectionSave([new TranslationCorrectionSaveOwner("v:9", [new TranslationCorrectionSaveField("A", "B", "C")])]);

        Assert.Equal(HttpStatusCode.Conflict, (await PutAsync(_reader, recipe.Id, "nl", gone)).StatusCode);
    }

    [Fact]
    public async Task Save_ABodyWithoutItsLists_Answers400()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();

        foreach (var body in new[] { "{}", """{"owners":[null]}""", """{"owners":[{"key":"recipe"}]}""" })
        {
            using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
            Assert.Equal(HttpStatusCode.BadRequest, (await _reader.PutAsync(RecipePaths.Translation(recipe.Id, "nl"), content, Token)).StatusCode);
        }
    }

    [Fact]
    public async Task Save_AMachineTextWithASpaceAtAnEnd_PutBackRemovesTheCorrection()
    {
        _fake.Known["Mix the chicken thigh with the ketjap manis."] = "Meng de kip met de ketjap manis. ";
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var step = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "step:0");

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(step, "Roeren."))).StatusCode);
        var corrected = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "step:0");
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(corrected, corrected.MachineText!))).StatusCode);

        Assert.Null(FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "step:0").MachineText);
    }

    [Fact]
    public async Task Sweep_MovesACorrectionWithItsTextAndCredit()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var step = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "step:0");
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(step, "Meng de kip met de ketjap."))).StatusCode);

        // The author reorders the steps: the corrected text stands at another position now.
        await SaveAsync(_author, recipe.Id, Satay() with
        {
            Version = recipe.Version,
            Steps =
            [
                new RecipeStep("Cook the rice with the onion and the salt.", 12, false),
                new RecipeStep("Mix the chicken thigh with the ketjap manis.", 15, true),
            ],
        });
        Assert.True(await SweepAsync());

        var page = await PageAsync(_second, recipe.Id, "nl");
        var moved = FieldOf(page, "step:1");
        Assert.Equal("Meng de kip met de ketjap.", moved.Translation);
        Assert.Equal("[nl] Mix the chicken thigh with the ketjap manis.", moved.MachineText);
        Assert.Equal(Reader, moved.CorrectedBy);
        Assert.Equal("[nl] Cook the rice with the onion and the salt.", FieldOf(page, "step:0").Translation);
    }

    [Fact]
    public async Task Sweep_ANewLineUnderTheSameHeadingTakesTheCorrectionOver_EvenSavedDuringTheCall()
    {
        var recipe = await PublishAsync(_author, HeadingRecipe());
        await SweepAsync();
        var heading = Assert.Single((await PageAsync(_reader, recipe.Id, "nl")).Owners.Single(owner => owner.Key == "recipe").Fields,
            field => field.Key == "line:0:section");

        // The author adds a fourth line under the same heading and changes a step, so the sweep calls the provider.
        await SaveAsync(_author, recipe.Id, HeadingRecipe() with
        {
            Version = recipe.Version,
            Ingredients =
            [
                new RecipeIngredientSave(600m, Unit.Gram, null, "chicken thigh", "en", "For the sauce", null, false),
                new RecipeIngredientSave(3m, Unit.Tablespoon, null, "Ketjap manis", "nl", "For the sauce", null, false),
                new RecipeIngredientSave(1m, Unit.Piece, null, "onion", "en", "For the sauce", null, false),
                new RecipeIngredientSave(null, Unit.None, null, "salt", "en", "For the sauce", "to taste", false),
            ],
            Steps =
            [
                new RecipeStep("Mix the chicken thigh with the ketjap manis and ginger.", 15, true),
                new RecipeStep("Cook the rice with the onion and the salt.", 12, false),
            ],
        });

        // While the provider works, the reader saves a correction of the heading.
        HttpResponseMessage? during = null;
        _fake.DuringCall = async () =>
        {
            if (during is null)
            {
                during = await PutAsync(_reader, recipe.Id, "nl", SaveOf(heading, "Voor de saus"));
            }
        };
        Assert.True(await SweepAsync());
        Assert.Equal(HttpStatusCode.OK, during!.StatusCode);

        // The new line took the correction over, with its credit; the machine overwrote nothing.
        await _app.WithDatabaseAsync(async database =>
        {
            var rows = (await database.TextTranslations.Where(row => row.RecipeId == recipe.Id).ToListAsync(Token))
                .Where(row => row.Key.EndsWith(":section", StringComparison.Ordinal)).OrderBy(row => row.Key).ToList();
            Assert.Equal(4, rows.Count);
            Assert.All(rows, row => Assert.Equal("Voor de saus", row.Text));
            Assert.All(rows, row => Assert.Equal("[nl] For the sauce", row.MachineText));
            Assert.All(rows, row => Assert.NotNull(row.CorrectedById));
            return 0;
        });
    }

    [Fact]
    public async Task AuthorChange_RemovesTheCorrection_AndTheMachineTranslatesAgain()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var step = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "step:0");
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(step, "Meng de kip."))).StatusCode);

        await SaveAsync(_author, recipe.Id, Satay() with
        {
            Version = recipe.Version,
            Steps =
            [
                new RecipeStep("Mix the chicken thigh with the ketjap manis and ginger.", 15, true),
                new RecipeStep("Cook the rice with the onion and the salt.", 12, false),
            ],
        });
        Assert.True(await SweepAsync());

        var changed = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "step:0");
        Assert.Equal("[nl] Mix the chicken thigh with the ketjap manis and ginger.", changed.Translation);
        Assert.Null(changed.MachineText);
        Assert.Null(changed.CorrectedBy);

        // A change of the recipe's language deletes the stored translations at once.
        await SaveAsync(_author, recipe.Id, Satay() with { Version = recipe.Version + 1, Language = "nl" });
        await _app.WithDatabaseAsync(async database =>
        {
            Assert.Equal(0, await database.TextTranslations.CountAsync(row => row.RecipeId == recipe.Id, Token));
            return 0;
        });
    }

    [Fact]
    public async Task Read_TheCreditLineNamesEveryone_NewestFirst_AndAFormerMemberHasNoName()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var page = await PageAsync(_reader, recipe.Id, "nl");
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(FieldOf(page, "name"), "Kippensate"))).StatusCode);
        _app.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_second, recipe.Id, "nl", SaveOf(FieldOf(page, "description"), "Zoet en pittig."))).StatusCode);

        var read = await GetAsync(_reader, recipe.Id);
        Assert.Equal(new string?[] { Second, Reader }, read.Translated!.DutchImprovedBy);

        await _app.WithDatabaseAsync(async database =>
        {
            var user = await database.Users.SingleAsync(user => user.DisplayName == Second, Token);
            user.DisplayName = "";
            await database.SaveChangesAsync(Token);
            return 0;
        });
        var after = await GetAsync(_reader, recipe.Id);
        Assert.Equal(new string?[] { null, Reader }, after.Translated!.DutchImprovedBy);
    }

    [Fact]
    public async Task SharePage_SaysImprovedByAMember_AndHoldsNoName()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var name = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "name");
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(name, "Kippensate"))).StatusCode);

        var link = await _author.MakeLinkAsync(recipe.Id);
        var html = await _app.Visitor("nl").GetStringAsync(ShareKit.PathOf(link), Token);
        Assert.Contains("Automatisch vertaald, verbeterd door een lid", html, StringComparison.Ordinal);
        Assert.DoesNotContain(Reader, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Search_FindsTheCorrectedName_AndNotTheMachineOldOne()
    {
        _fake.Known["Chicken satay with rice"] = "Kippensate met rijst";
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        Assert.Single(await ListAsync(_reader, "kippensate"));

        var name = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "name");
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(name, "Sate van kip"))).StatusCode);

        // The card shows the corrected name too.
        Assert.Equal("Sate van kip", Assert.Single(await ListAsync(_reader, "sate")).NameIn("nl"));
        Assert.Empty(await ListAsync(_reader, "kippensate"));
    }

    [Fact]
    public async Task Save_AtTheDailyLimit_Answers429()
    {
        var recipe = await PublishAsync(_author);
        await SweepAsync();
        var name = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "name");

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(name, "Kippensate"))).StatusCode);
        Assert.Contains(_app.Logs.Lines, line => line.Contains($"Recipe {recipe.Id}: 1 translated texts corrected", StringComparison.Ordinal));
        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains("Kippensate", StringComparison.Ordinal) || line.Contains(Reader, StringComparison.Ordinal));

        var memberId = await _app.WithDatabaseAsync(async database => (await database.Users.SingleAsync(user => user.DisplayName == Reader, Token)).Id);
        var limits = _app.Services.GetRequiredService<RequestLimits>();
        for (var i = 2; i < DailyLimits.TranslationCorrections; i++)
        {
            Assert.Null(limits.TryCountDay("translation-correction", memberId, DailyLimits.TranslationCorrections));
        }

        // One save is left. A refused save and one that changes nothing do not take it.
        var corrected = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "name");
        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(corrected, ""))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(corrected, "Kippensate"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_reader, recipe.Id, "nl", SaveOf(corrected, "Kipsate"))).StatusCode);

        var last = FieldOf(await PageAsync(_reader, recipe.Id, "nl"), "name");
        var response = await PutAsync(_reader, recipe.Id, "nl", SaveOf(last, "Iets anders"));
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.True(response.Headers.RetryAfter?.Delta > TimeSpan.Zero);
    }

    [Fact]
    public async Task GetPage_ListsAContributedVariationApartFromTheRecipe()
    {
        var recipe = await PublishAsync(_author);
        var bo = _app.CreateClientFor("Bo");
        var save = new ContributedVariationSave(
            recipe.Version,
            "Extra pittig",
            [new(VariationChangeKind.Add, null, new RecipeIngredientSave(1m, Unit.Piece, null, "chilipeper", "nl", null, "fijngesneden", false))],
            [new RecipeVariationStep("Voeg de chilipeper toe.", null, false, null, 1)],
            Language: "nl");
        var added = await bo.PostAsync(RecipePaths.Variations(recipe.Id), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        Assert.True(await SweepAsync());

        // The Dutch variation reads English: it is on the English page, apart from the recipe, which reads Dutch there.
        var english = await PageAsync(_reader, recipe.Id, "en");
        var contribution = Assert.Single(english.Owners, owner => owner.Key.StartsWith("c:", StringComparison.Ordinal));
        Assert.Equal("Extra pittig", contribution.Title);
        Assert.Contains(contribution.Fields, field => field.Key == "step:0");
        Assert.DoesNotContain(english.Owners, owner => owner.Key == "recipe");

        var dutch = await PageAsync(_reader, recipe.Id, "nl");
        Assert.Contains(dutch.Owners, owner => owner.Key == "recipe");
        Assert.DoesNotContain(dutch.Owners, owner => owner.Key.StartsWith("c:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TranslationLanguageOf_TheAuthorAndTheAdminOfATranslatedRecipe_GetTheOtherLanguage()
    {
        var draft = await ShareKit.CreateDraftAsync(_author);
        Assert.Null(RecipeText.TranslationLanguageOf(draft, admin: false));
        var recipe = await PublishAsync(_author);
        Assert.Null(RecipeText.TranslationLanguageOf(await GetAsync(_author, recipe.Id), admin: false));

        await SweepAsync();

        Assert.Equal("nl", RecipeText.TranslationLanguageOf(await GetAsync(_author, recipe.Id), admin: false));
        Assert.Null(RecipeText.TranslationLanguageOf(await GetAsync(_reader, recipe.Id), admin: false));
        Assert.Equal("nl", RecipeText.TranslationLanguageOf(await GetAsync(_reader, recipe.Id), admin: true));
        Assert.Null(RecipeText.TranslationLanguageOf(null, admin: true));
    }

    [Theory]
    [InlineData(new[] { "Sam" }, "improved by Sam")]
    [InlineData(new[] { "Sam", null }, "improved by Sam and former member")]
    [InlineData(new[] { "Sam", "Bo", "Kim" }, "improved by Sam, Bo and 1 other")]
    [InlineData(new[] { "Sam", "Bo", "Kim", "Lee" }, "improved by Sam, Bo and 2 others")]
    public void ImprovedBy_EachNumberOfNames_NamesAtMostTwo(string?[] names, string expected) =>
        Assert.Equal(expected, RecipeText.ImprovedBy(new EnglishWords(), names), ignoreCase: true);

    [Fact]
    public void ImprovedBy_NoNames_SaysNothing() => Assert.Null(RecipeText.ImprovedBy(new EnglishWords(), []));

    [Fact]
    public void DraftOf_AReload_KeepsTypedTextAndTakesTheNewestOfAnUntouchedOne()
    {
        static CorrectionField Field(string hash, string original, string translation) =>
            new(hash, "name", original, translation, null, null, false);
        var previous = CorrectionDraft.Of("v:0", [Field("A", "one", "een"), Field("B", "two", "twee"), Field("C", "three", "drie")]);
        previous[0].Text = "typed";
        previous[2].Text = "typed too";

        var drafts = CorrectionDraft.Of("v:0",
            [Field("A", "one", "een, nieuw"), Field("B", "two", "twee, nieuw"), Field("C", "3", "drie, nieuw")], previous);

        Assert.Equal(new[] { "typed", "twee, nieuw", "drie, nieuw" }, drafts.Select(draft => draft.Text).ToArray());
        Assert.Equal("een, nieuw", drafts[0].Field.Translation);
        Assert.True(drafts[0].IsChanged);
        Assert.False(drafts[1].IsChanged);
        Assert.Equal("v-0-A", drafts[0].Id);
    }
}
