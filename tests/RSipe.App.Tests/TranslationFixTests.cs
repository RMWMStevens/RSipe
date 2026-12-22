using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Tests.Support;
using RSipe.App.Translations;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Translation;

namespace RSipe.App.Tests;

// The fix call of the translation sweep, with the real check on a fake provider: one extra call for the flagged texts,
// the better version stored, the cap and the failures kept as today, and a log that counts but never holds a word.
public sealed class TranslationFixTests : IAsyncLifetime
{
    private readonly FakeTranslator _fake = new();
    private readonly AppFactory _app;
    private HttpClient _author = null!;
    private HttpClient _reader = null!;

    public TranslationFixTests() => _app = new AppFactory { Translator = _fake, Check = new TranslationCheck() };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _author = _app.CreateClientFor(ShareKit.Cook);
        _reader = _app.CreateClientFor("Reader");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task<bool> SweepAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TranslationOrchestrator>().SweepAsync(Token);
    }

    private static Task<RecipeDetails> PublishAsync(HttpClient client, RecipeSave? save = null) =>
        ShareKit.CreatePublishedAsync(client, save ?? ShareKit.Satay(language: "en"));

    private static async Task<RecipeDetails> GetAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(id), RSipeJsonContext.Default.RecipeDetails, Token))!;

    // Clean Dutch answers for every text of the satay recipe, so only the text a test means to flag is flagged. "manis"
    // passes as a word of the request's names (the ingredient Ketjap manis).
    private void AnswerCleanDutch()
    {
        _fake.Known["Chicken satay with rice"] = "Kip saté met rijst";
        _fake.Known["Sweet and spicy chicken with a quick peanut sauce."] = "Zoet en pittig kipgerecht met een snelle pindasaus.";
        _fake.Known["in cubes"] = "in blokjes";
        _fake.Known["For the sauce"] = "Voor de saus";
        _fake.Known["finely chopped"] = "fijngehakt";
        _fake.Known["to taste"] = "naar smaak";
        _fake.Known["Mix the chicken thigh with the ketjap manis."] = "Meng de kip met de ketjap manis.";
        _fake.Known["Cook the rice with the onion and the salt."] = "Kook de rijst met de ui en het zout.";
    }

    // The first answer leaves "hot sauce" in the last step: "sauce" is not a Dutch word, so the check flags that text.
    private void AnswerOneFlaggedText()
    {
        AnswerCleanDutch();
        _fake.Known["Cook the rice with the onion and the salt."] = "Kook de rijst met de ui en het zout en serveer de hot sauce.";
    }

    private static TranslationResult FixAnswer(string step) =>
        new(new Dictionary<string, string> { ["step:1"] = step }, new Dictionary<string, string>(), new TranslationUsage(10, 10));

    [Fact]
    public async Task Sweep_AFlaggedText_GetsOneFixCallAndStoresTheBetterVersion()
    {
        AnswerOneFlaggedText();
        _fake.Override = (call, _) => call == 1 ? FixAnswer("Kook de rijst met de ui en het zout.") : null;
        var recipe = await PublishAsync(_author);

        Assert.True(await SweepAsync());

        Assert.Equal(2, _fake.Calls.Count);
        var fix = _fake.Calls[1];
        Assert.Equal(["step:1"], fix.Texts.Keys);
        Assert.Equal("Cook the rice with the onion and the salt.", fix.Texts["step:1"]);
        Assert.Equal("Kook de rijst met de ui en het zout en serveer de hot sauce.", fix.Previous!["step:1"]);
        Assert.Equal(new[] { "sauce" }, fix.Flagged!["step:1"]);
        Assert.Empty(fix.Names);

        var dutch = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("Kook de rijst met de ui en het zout.", dutch.Steps[1].Text);
        Assert.Equal("Kip saté met rijst", dutch.Name);
        Assert.Equal("Meng de kip met de ketjap manis.", dutch.Steps[0].Text);

        // The log counts the kinds, and never holds the flagged word or a text.
        Assert.Contains(_app.Logs.Lines, line => line.Contains("the check flagged 1 texts") && line.Contains("Word 1") && line.Contains("fixed 1") && line.Contains("0 still flagged"));
        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains("sauce", StringComparison.Ordinal) || line.Contains("Kook de rijst", StringComparison.Ordinal));

        // The recipe is done: the next sweep makes no call, also not for the text that was flagged.
        Assert.True(await SweepAsync());
        Assert.Equal(2, _fake.Calls.Count);
    }

    [Fact]
    public async Task Sweep_AFixCallThatDoesNotHelp_KeepsTheFirstAnswerAndCountsItStillFlagged()
    {
        AnswerOneFlaggedText();
        _fake.Override = (call, _) => call == 1 ? FixAnswer("Kook de rijst met de ui en het zout en serveer de hot sauce.") : null;
        var recipe = await PublishAsync(_author);

        Assert.True(await SweepAsync());

        Assert.Equal(2, _fake.Calls.Count);
        var dutch = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("Kook de rijst met de ui en het zout en serveer de hot sauce.", dutch.Steps[1].Text);
        Assert.Contains(_app.Logs.Lines, line => line.Contains("fixed 0") && line.Contains("1 still flagged"));

        Assert.True(await SweepAsync());
        Assert.Equal(2, _fake.Calls.Count);
    }

    // The first answer leaves two words in ("until" and "sauce"), the fix answer one of them.
    [Fact]
    public async Task Sweep_AFixCallThatHelpsInPart_StoresItAndCountsItStillFlagged()
    {
        AnswerCleanDutch();
        _fake.Known["Cook the rice with the onion and the salt."] = "Kook de rijst met de ui en het zout until zacht en serveer de hot sauce.";
        _fake.Override = (call, _) => call == 1 ? FixAnswer("Kook de rijst met de ui en het zout en serveer de hot sauce.") : null;
        var recipe = await PublishAsync(_author);

        Assert.True(await SweepAsync());

        var dutch = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("Kook de rijst met de ui en het zout en serveer de hot sauce.", dutch.Steps[1].Text);
        Assert.Contains(_app.Logs.Lines, line => line.Contains("fixed 0") && line.Contains("1 still flagged"));
    }

    [Fact]
    public async Task Sweep_ALanguageChangeDuringTheFixCall_StoresNothing()
    {
        AnswerOneFlaggedText();
        var recipe = await PublishAsync(_author);
        _fake.Override = (call, _) => call == 1 ? FixAnswer("Kook de rijst met de ui en het zout.") : null;
        _fake.DuringCall = async () =>
        {
            if (_fake.Calls.Count != 2)
                return;

            _fake.DuringCall = null;
            var save = ShareKit.Satay(language: "nl") with { Version = recipe.Version };
            var saved = await _author.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        };

        await SweepAsync();

        Assert.Equal(2, _fake.Calls.Count);
        Assert.Null((await GetAsync(_reader, recipe.Id)).Translated);
        Assert.Contains(_app.Logs.Lines, line => line.Contains("is dropped", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sweep_AtTheDailyCap_KeepsTheFirstAnswerAndStopsTheSweep()
    {
        await using var app = new AppFactory
        {
            Translator = _fake,
            Check = new TranslationCheck(),
            Settings = new Dictionary<string, string?> { ["Translation:DailyCap"] = "1" },
        };
        await app.MigrateDatabaseAsync(Token);
        var author = app.CreateClientFor(ShareKit.Cook);
        AnswerOneFlaggedText();
        var recipe = await PublishAsync(author);

        await using var scope = app.Services.CreateAsyncScope();
        var finished = await scope.ServiceProvider.GetRequiredService<TranslationOrchestrator>().SweepAsync(Token);

        Assert.False(finished);
        Assert.Single(_fake.Calls);
        var dutch = (await GetAsync(author, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("Kook de rijst met de ui en het zout en serveer de hot sauce.", dutch.Steps[1].Text);
        Assert.Contains(app.Logs.Lines, line => line.Contains("daily cap", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sweep_AFixCallThatFails_KeepsTheFirstAnswerAndStopsTheSweep()
    {
        AnswerOneFlaggedText();
        _fake.Override = (call, _) => call == 1 ? throw new TranslationException(TranslationFailure.Unavailable, "the provider is down") : null;
        var recipe = await PublishAsync(_author);

        Assert.False(await SweepAsync());

        Assert.Equal(2, _fake.Calls.Count);
        var dutch = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("Kook de rijst met de ui en het zout en serveer de hot sauce.", dutch.Steps[1].Text);
        Assert.Contains(_app.Logs.Lines, line => line.Contains("the fix call failed") && line.Contains("Unavailable", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sweep_AFixCallWithABadAnswer_KeepsTheFirstAnswerAndDoesNotStopTheSweep()
    {
        AnswerOneFlaggedText();
        _fake.Override = (call, _) => call == 1 ? throw new TranslationException(TranslationFailure.BadAnswer, "not the JSON asked for") : null;
        var recipe = await PublishAsync(_author);

        Assert.True(await SweepAsync());

        Assert.Equal(2, _fake.Calls.Count);
        var dutch = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("Kook de rijst met de ui en het zout en serveer de hot sauce.", dutch.Steps[1].Text);
    }

    [Fact]
    public async Task Sweep_AnAnswerThatPassesTheCheck_MakesNoFixCall()
    {
        AnswerCleanDutch();
        var recipe = await PublishAsync(_author);

        Assert.True(await SweepAsync());

        Assert.Single(_fake.Calls);
        var dutch = (await GetAsync(_reader, recipe.Id)).Translated!.Dutch!;
        Assert.Equal("Kook de rijst met de ui en het zout.", dutch.Steps[1].Text);
        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains("the check flagged", StringComparison.Ordinal));
    }
}
