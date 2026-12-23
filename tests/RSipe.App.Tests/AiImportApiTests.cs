using System.Text;
using System.Text.Json;
using RSipe.App.Import;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Import;

namespace RSipe.App.Tests;

// The AI text import as a background job: the checks on the body and the language, the 202 answer, the daily limit (shared with
// the photo import) and the log, with a fake reader. What the read itself does is in ImportJobApiTests.
public sealed class AiImportApiTests
{
    private const string Cook = "Test cook";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static StringContent Text(string text, string? language = null) =>
        new(JsonSerializer.Serialize(new TextImportRequest(text, language), RSipeJsonContext.Default.TextImportRequest), Encoding.UTF8, "application/json");

    private static async Task<AiImportAnswer> AnswerOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AiImportAnswer, Token))!;

    private static async Task<AppFactory> StartAsync(FakeRecipeReader? reader)
    {
        var factory = new AppFactory { RecipeReader = reader };
        await factory.MigrateDatabaseAsync(Token);
        return factory;
    }

    [Fact]
    public async Task Text_Answers202WithTheJobId_AndTheJobEndsDoneWithTheRecipe()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var id = await client.StartTextJobAsync("  Soup\n2 eggs\n  ");
        var job = await client.WaitForJobAsync(id);
        var read = await client.JobAsync(id);

        Assert.Equal((ImportJobStatus.Done, "Tomato soup", (AiImportReason?)null, 0), (job.Status, job.RecipeName, job.Reason, job.PhotoCount));
        Assert.Equal(System.Net.HttpStatusCode.OK, read.StatusCode);
        Assert.Equal("Tomato soup", (await AnswerOf(read)).Recipe!.Name);
        Assert.Equal(["Soup\n2 eggs"], reader.Texts.Snapshot());
    }

    [Fact]
    public async Task Text_WithALanguageThatIsNotNlOrEn_Answers400_AndNoJobIsMade()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostTextAsync("Soup\n2 eggs", "fr");

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(reader.Texts.Snapshot());
        Assert.Empty(await client.JobsAsync());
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
            // A photo import counts against the same limit as text, once, whatever its number of photos or kind.
            using var ok = count % 2 == 0
                ? await client.PostPhotosAsync(count % 3 + 1)
                : await client.PostTextAsync("Soup\n2 eggs\nBoil them.");
            Assert.Equal(System.Net.HttpStatusCode.Accepted, ok.StatusCode);
        }

        var limitedText = await client.PostTextAsync("Soup\n2 eggs");
        var limitedPhotos = await client.PostPhotosAsync(3);
        var free = await other.PostTextAsync("Soup\n2 eggs");

        Assert.Equal(System.Net.HttpStatusCode.TooManyRequests, limitedText.StatusCode);
        Assert.True(limitedText.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal(System.Net.HttpStatusCode.TooManyRequests, limitedPhotos.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, free.StatusCode);
        await ImportJobKit.WaitUntilAsync(() => reader.PhotoCalls.Count == AiImportBudget.PerMember / 2, "the photo reads");
        await ImportJobKit.WaitUntilAsync(() => reader.Texts.Count == AiImportBudget.PerMember / 2 + 1, "the text reads");
    }

    [Fact]
    public async Task Text_LogsOneLineWithTheTokens_AndNeverTheText()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var id = await client.StartTextJobAsync("Secret grandma stew\n3 potatoes\nPeel.");
        await client.WaitForJobAsync(id);

        var lines = app.Logs.Lines.Where(line => line.Contains("RSipe.App.Import", StringComparison.Ordinal)).ToList();
        Assert.Contains(lines, line => line.Contains($"Import text: job {id} queued", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Import job", StringComparison.Ordinal) && line.Contains("read, 2100 tokens in, 410 out", StringComparison.Ordinal));
        Assert.DoesNotContain(app.Logs.Lines, line => line.Contains("Secret grandma stew", StringComparison.Ordinal) || line.Contains("potatoes", StringComparison.Ordinal));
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

        Assert.Equal(System.Net.HttpStatusCode.UnsupportedMediaType, form.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Empty(reader.Texts.Snapshot());
        Assert.Empty(await client.JobsAsync());
    }

    [Fact]
    public async Task Text_WithoutASignedInMember_Gives401()
    {
        await using var app = await StartAsync(new FakeRecipeReader());
        using var client = app.CreateClient();

        var response = await client.PostAsync(ImportPaths.Text, Text("Soup"), Token);

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Text_NoReader_AnswersNotSetUp_AndNoJobIsMade()
    {
        await using var app = await StartAsync(null);
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Text, Text("Soup\n2 eggs"), Token);

        Assert.Equal(AiImportReason.NotSetUp, (await AnswerOf(response)).Reason);
        Assert.Empty(await client.JobsAsync());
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
