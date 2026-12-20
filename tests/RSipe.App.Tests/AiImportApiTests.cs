using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using RSipe.App.Import;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Photos;
using RSipe.Lib.Tests.Photos;

namespace RSipe.App.Tests;

// The photo import and the AI text import: the checks on the body, the answers, the daily limits and the log, with a fake reader.
public sealed class AiImportApiTests
{
    private const string Cook = "Test cook";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static ByteArrayContent Jpeg(byte[]? bytes = null, string contentType = "image/jpeg")
    {
        var content = new ByteArrayContent(bytes ?? PhotoKit.Large());
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        return content;
    }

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

    [Fact]
    public async Task Photo_WithoutASignedInMember_Gives401_AndTheReaderIsNotCalled()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClient();

        var response = await client.PostAsync(ImportPaths.Photo, Jpeg(), Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(reader.Photos);
    }

    [Fact]
    public async Task Photo_AJpeg_ReturnsTheRecipe_AndTheReaderGotTheWholePhoto()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);
        var photo = PhotoKit.Large();

        var response = await client.PostAsync(ImportPaths.Photo, Jpeg(photo), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var answer = await AnswerOf(response);
        Assert.Equal("Tomato soup", answer.Recipe!.Name);
        Assert.Null(answer.Reason);
        Assert.Equal([photo.Length], reader.Photos);
    }

    [Fact]
    public async Task Photo_NoReader_AnswersNotSetUp()
    {
        await using var app = await StartAsync(null);
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Photo, Jpeg(), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AiImportReason.NotSetUp, (await AnswerOf(response)).Reason);
    }

    [Fact]
    public async Task Photo_OtherTypeGives415_TooBigGives413_NotAJpegGives400_AndTheReaderIsNotCalled()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var png = await client.PostAsync(ImportPaths.Photo, Jpeg(contentType: "image/png"), Token);
        var tooBig = await client.PostAsync(ImportPaths.Photo, Jpeg(new byte[PhotoLimits.LargeBytes + 1]), Token);
        var notJpeg = await client.PostAsync(ImportPaths.Photo, Jpeg("this is not a photo"u8.ToArray()), Token);
        var withMetadata = await client.PostAsync(ImportPaths.Photo, Jpeg(JpegKit.Make(1600, 1200, extra: JpegKit.Exif())), Token);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, png.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooBig.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, notJpeg.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withMetadata.StatusCode);
        Assert.Empty(reader.Photos);
    }

    [Fact]
    public async Task Photo_AfterAnImport_NothingIsWrittenToTheDataFolder()
    {
        await using var app = await StartAsync(new FakeRecipeReader());
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Photo, Jpeg(), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(Directory.Exists(app.PhotoFolder) && Directory.EnumerateFileSystemEntries(app.PhotoFolder, "*", SearchOption.AllDirectories).Any());
    }

    [Theory]
    [InlineData(RecipeReadFailure.Unauthorized, AiImportReason.NotSetUp)]
    [InlineData(RecipeReadFailure.CreditUsedUp, AiImportReason.Paused)]
    [InlineData(RecipeReadFailure.RateLimited, AiImportReason.Busy)]
    [InlineData(RecipeReadFailure.BadAnswer, AiImportReason.Failed)]
    [InlineData(RecipeReadFailure.Unavailable, AiImportReason.Failed)]
    public async Task Photo_WhenTheReaderFails_AnswersTheReasonOfTheFailure(RecipeReadFailure failure, AiImportReason reason)
    {
        var reader = new FakeRecipeReader { Failure = new RecipeReadException(failure, "failed") };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Photo, Jpeg(), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(reason, (await AnswerOf(response)).Reason);
    }

    [Fact]
    public async Task Photo_WhenTheProviderRefusesTheKey_LogsAnErrorThatNamesTheFix()
    {
        var reader = new FakeRecipeReader { Failure = new RecipeReadException(RecipeReadFailure.Unauthorized, "The provider answered 401") };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        await client.PostAsync(ImportPaths.Photo, Jpeg(), Token);

        Assert.Contains(app.Logs.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("Mistral__ApiKey", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Photo_AnAnswerWithNoIngredientsAndNoSteps_IsNoRecipe()
    {
        var reader = new FakeRecipeReader { Result = new RecipeReadResult(new ImportedRecipe("", null, null, null, null, null, [], []), 900, 20) };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Photo, Jpeg(), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AiImportReason.NoRecipe, (await AnswerOf(response)).Reason);
    }

    [Fact]
    public async Task Photo_AMemberGetsTwentyAiImportsADay_ThenAn429WithRetryAfter_AndAnotherMemberIsNotLimited()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);
        using var other = app.CreateClientFor("Other cook");

        for (var count = 0; count < AiImportBudget.PerMember; count++)
        {
            // Text counts against the same limit as photos.
            using var ok = await client.PostAsync(count % 2 == 0 ? ImportPaths.Photo : ImportPaths.Text, count % 2 == 0 ? Jpeg() : Text("Soup\n2 eggs\nBoil them."), Token);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        var limited = await client.PostAsync(ImportPaths.Photo, Jpeg(), Token);
        var free = await other.PostAsync(ImportPaths.Photo, Jpeg(), Token);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
        Assert.Equal(AiImportBudget.PerMember + 1, reader.Photos.Count + reader.Texts.Count);
    }

    [Fact]
    public async Task EveryImport_LogsOneLineWithTheTokens_AndNeverThePhotoOrTheText()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        await client.PostAsync(ImportPaths.Photo, Jpeg(), Token);
        await client.PostAsync(ImportPaths.Text, Text("Secret grandma stew\n3 potatoes\nPeel."), Token);

        var lines = app.Logs.Lines.Where(line => line.Contains("RSipe.App.Import", StringComparison.Ordinal)).ToList();
        Assert.Contains(lines, line => line.Contains("Import photo: read, 2100 tokens in, 410 out", StringComparison.Ordinal));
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

    private sealed class SettableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void Budget_StopsAMemberAtTwentyAndAllMembersAtOneHundred_AndStartsAgainAtMidnightUtc()
    {
        var clock = new SettableClock(new DateTimeOffset(2026, 12, 20, 22, 0, 0, TimeSpan.Zero));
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
        clock.Now = clock.Now.AddHours(2);
        Assert.Null(budget.TryTake(1));
        Assert.Null(budget.TryTake(6));
    }
}
