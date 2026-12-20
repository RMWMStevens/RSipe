using System.Text;
using System.Text.Json;
using RSipe.App.Import;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Import;

namespace RSipe.App.Tests;

// The AI text import: the checks on the body, the answers, the daily limit (shared with the photo import) and the log, with a fake
// reader. The photo import is a job: ImportJobApiTests.
public sealed class AiImportApiTests
{
    private const string Cook = "Test cook";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static StringContent Text(string text) =>
        new(JsonSerializer.Serialize(new TextImportRequest(text), RSipeJsonContext.Default.TextImportRequest), Encoding.UTF8, "application/json");

    private static async Task<AiImportAnswer> AnswerOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AiImportAnswer, Token))!;

    private static async Task<AppFactory> StartAsync(FakeRecipeReader? reader)
    {
        var factory = new AppFactory { RecipeReader = reader };
        await factory.MigrateDatabaseAsync(Token);
        return factory;
    }

    [Theory]
    [InlineData(RecipeReadFailure.Unauthorized, AiImportReason.NotSetUp)]
    [InlineData(RecipeReadFailure.CreditUsedUp, AiImportReason.Paused)]
    [InlineData(RecipeReadFailure.RateLimited, AiImportReason.Busy)]
    [InlineData(RecipeReadFailure.BadAnswer, AiImportReason.Failed)]
    [InlineData(RecipeReadFailure.Unavailable, AiImportReason.Failed)]
    [InlineData(RecipeReadFailure.TimedOut, AiImportReason.TimedOut)]
    public async Task Text_WhenTheReaderFails_AnswersTheReasonOfTheFailure(RecipeReadFailure failure, AiImportReason reason)
    {
        var reader = new FakeRecipeReader { Failure = new RecipeReadException(failure, "failed") };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Text, Text("Soup\n2 eggs"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(reason, (await AnswerOf(response)).Reason);
    }

    [Fact]
    public async Task Text_WhenTheProviderRefusesTheKey_LogsAnErrorThatNamesTheFix()
    {
        var reader = new FakeRecipeReader { Failure = new RecipeReadException(RecipeReadFailure.Unauthorized, "The provider answered 401") };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        await client.PostAsync(ImportPaths.Text, Text("Soup\n2 eggs"), Token);

        Assert.Contains(app.Logs.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("Mistral__ApiKey", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Text_AnAnswerWithNoIngredientsAndNoSteps_IsNoRecipe()
    {
        var reader = new FakeRecipeReader { Result = new RecipeReadResult(new ImportedRecipe("", null, null, null, null, null, [], []), 900, 20) };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Text, Text("Soup\n2 eggs"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AiImportReason.NoRecipe, (await AnswerOf(response)).Reason);
    }

    [Fact]
    public async Task Text_AMemberGetsTwentyAiImportsADay_ThenAn429WithRetryAfter_AndAnotherMemberIsNotLimited()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);
        using var other = app.CreateClientFor("Other cook");

        for (var count = 0; count < AiImportBudget.PerMember; count++)
        {
            // A photo import counts against the same limit as text, once, whatever its number of photos.
            using var ok = count % 2 == 0
                ? await client.PostPhotosAsync(count % 3 + 1)
                : await client.PostAsync(ImportPaths.Text, Text("Soup\n2 eggs\nBoil them."), Token);
            Assert.Equal(count % 2 == 0 ? HttpStatusCode.Accepted : HttpStatusCode.OK, ok.StatusCode);
        }

        var limitedText = await client.PostAsync(ImportPaths.Text, Text("Soup\n2 eggs"), Token);
        var limitedPhotos = await client.PostPhotosAsync(3);
        var free = await other.PostAsync(ImportPaths.Text, Text("Soup\n2 eggs"), Token);

        Assert.Equal(HttpStatusCode.TooManyRequests, limitedText.StatusCode);
        Assert.True(limitedText.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal(HttpStatusCode.TooManyRequests, limitedPhotos.StatusCode);
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
        await ImportJobKit.WaitUntilAsync(() => reader.PhotoCalls.Count == AiImportBudget.PerMember / 2, "the photo reads");
    }

    [Fact]
    public async Task Text_LogsOneLineWithTheTokens_AndNeverTheText()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        await client.PostAsync(ImportPaths.Text, Text("Secret grandma stew\n3 potatoes\nPeel."), Token);

        var lines = app.Logs.Lines.Where(line => line.Contains("RSipe.App.Import", StringComparison.Ordinal)).ToList();
        Assert.Contains(lines, line => line.Contains("Import text: read, 2100 tokens in, 410 out", StringComparison.Ordinal));
        Assert.DoesNotContain(app.Logs.Lines, line => line.Contains("Secret grandma stew", StringComparison.Ordinal) || line.Contains("potatoes", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Text_ReturnsTheRecipe_AndTheReaderGotTheTrimmedText()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Text, Text("  Soup\n2 eggs\n  "), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Tomato soup", (await AnswerOf(response)).Recipe!.Name);
        Assert.Equal(["Soup\n2 eggs"], reader.Texts);
    }

    [Fact]
    public async Task Text_NotJson_Gives415_AndBlankOrTooLongText_Gives400()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var form = await client.PostAsync(ImportPaths.Text, new StringContent("text=soup", Encoding.UTF8, "application/x-www-form-urlencoded"), Token);
        var blank = await client.PostAsync(ImportPaths.Text, Text("  "), Token);
        var tooLong = await client.PostAsync(ImportPaths.Text, Text(new string('x', RecipeTextParser.TextMax + 1)), Token);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, form.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Empty(reader.Texts);
    }

    [Fact]
    public async Task Text_WithoutASignedInMember_Gives401()
    {
        await using var app = await StartAsync(new FakeRecipeReader());
        using var client = app.CreateClient();

        var response = await client.PostAsync(ImportPaths.Text, Text("Soup"), Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Text_NoReader_AnswersNotSetUp()
    {
        await using var app = await StartAsync(null);
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Text, Text("Soup\n2 eggs"), Token);

        Assert.Equal(AiImportReason.NotSetUp, (await AnswerOf(response)).Reason);
    }

    [Fact]
    public void Budget_StopsAMemberAtTwentyAndAllMembersAtOneHundred_AndStartsAgainAtMidnightUtc()
    {
        var clock = new TestClock();
        clock.Advance(TimeSpan.FromHours(13)); // 09:00 becomes 22:00 UTC
        var budget = new AiImportBudget(clock);

        for (var count = 0; count < AiImportBudget.PerMember; count++)
        {
            Assert.Null(budget.TryTake(1));
        }

        Assert.Equal(TimeSpan.FromHours(2), budget.TryTake(1));
        for (var member = 2; member <= 5; member++)
        {
            for (var count = 0; count < AiImportBudget.PerMember; count++)
            {
                Assert.Null(budget.TryTake(member));
            }
        }

        Assert.NotNull(budget.TryTake(6));
        clock.Advance(TimeSpan.FromHours(2));
        Assert.Null(budget.TryTake(1));
        Assert.Null(budget.TryTake(6));
    }
}
