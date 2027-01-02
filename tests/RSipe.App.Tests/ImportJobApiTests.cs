using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Import;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Photos;
using RSipe.Lib.Tests.Photos;
using static RSipe.App.Tests.Support.PushKit;

namespace RSipe.App.Tests;

// The import as a background job, of photos and of pasted text: the 202 answer, the read in the background, the member's own
// list, the stopped and the swept jobs, with a fake reader. See docs/features/import-jobs.md.
public sealed class ImportJobApiTests
{
    private const string Cook = "Test cook";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<AppFactory> StartAsync(FakeRecipeReader? reader)
    {
        var factory = new AppFactory { RecipeReader = reader };
        await factory.MigrateDatabaseAsync(Token);
        return factory;
    }

    // The sign-in with login on, because only then do the tests control the clock.
    private static async Task<(AppFactory App, HttpClient Client, int UserId)> StartSignedInAsync(FakeRecipeReader reader)
    {
        var app = new AppFactory { RecipeReader = reader, LoginEnabled = true };
        await app.MigrateDatabaseAsync(Token);
        var userId = await app.AddMemberAsync("Mia", "mia@example.com");
        return (app, app.ClientWithSession(await app.SignInAsync("mia@example.com")), userId);
    }

    // A job row that no read holds: what a restart leaves behind.
    private static Task<int> AddOrphanJobAsync(AppFactory app, int userId) =>
        app.WithDatabaseAsync(async database =>
        {
            var job = new ImportJob { UserId = userId, Status = ImportJobStatus.Reading, PhotoCount = 2, CreatedAt = app.Clock.GetUtcNow().UtcDateTime };
            database.ImportJobs.Add(job);
            await database.SaveChangesAsync(Token);
            return job.Id;
        });

    // A text job row that no read holds, with the parser's recipe of the text in it: what a restart leaves behind.
    private static Task<int> AddOrphanTextJobAsync(AppFactory app, int userId, string text) =>
        app.WithDatabaseAsync(async database =>
        {
            var parsed = RecipeTextParser.Parse(text);
            var job = new ImportJob
            {
                UserId = userId,
                Status = ImportJobStatus.Reading,
                PhotoCount = 0,
                ResultJson = JsonSerializer.Serialize(parsed, RSipeJsonContext.Default.ImportedRecipe),
                CreatedAt = app.Clock.GetUtcNow().UtcDateTime,
            };
            database.ImportJobs.Add(job);
            await database.SaveChangesAsync(Token);
            return job.Id;
        });

    private static async Task<AiImportAnswer> AnswerOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AiImportAnswer, Token))!;

    private static async Task AddCatalogueMarkersAsync(AppFactory app)
    {
        await app.WithDatabaseAsync(async database =>
        {
            database.Ingredients.AddRange(
                new Ingredient { NameNl = "checkedmarker", NameNlNormalized = "checkedmarker", LabelsVerified = true },
                new Ingredient { NameNl = "uncheckedmarker", NameNlNormalized = "uncheckedmarker", LabelsVerified = false });
            await database.SaveChangesAsync(Token);
            return true;
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Job_SendsOnlyCheckedIngredientNamesToTheReader(bool photo)
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        await AddCatalogueMarkersAsync(app);
        using var client = app.CreateClientFor(Cook);

        var id = photo ? await client.StartJobAsync() : await client.StartTextJobAsync(ImportJobKit.ParsedText);
        await client.WaitForJobAsync(id);

        var catalogue = Assert.Single(reader.Catalogues.Snapshot());
        Assert.Contains(catalogue, ingredient => ingredient.NameNl == "checkedmarker");
        Assert.DoesNotContain(catalogue, ingredient => ingredient.NameNl == "uncheckedmarker");
        var checkedCount = await app.WithDatabaseAsync(database => database.Ingredients.CountAsync(ingredient => ingredient.LabelsVerified, Token));
        Assert.Equal(checkedCount, catalogue.Count);
    }

    [Fact]
    public async Task Job_StoresOnlySuggestionsThatNameACheckedIngredientExactly()
    {
        var reader = new FakeRecipeReader
        {
            Result = new RecipeReadResult(FakeRecipeReader.Soup with
            {
                Ingredients =
                [
                    new ImportedLine("1 unknown", null, "1 checkedmarker"),
                    new ImportedLine("1 unknown", null, "1 uncheckedmarker"),
                    new ImportedLine("1 unknown", null, "1 Checkedmarker"),
                ],
            }, 10, 5),
        };
        await using var app = await StartAsync(reader);
        await AddCatalogueMarkersAsync(app);
        using var client = app.CreateClientFor(Cook);

        var id = await client.StartTextJobAsync(ImportJobKit.ParsedText);
        await client.WaitForJobAsync(id);
        var answer = await AnswerOf(await client.JobAsync(id));

        Assert.Equal("1 checkedmarker", answer.Recipe!.Ingredients[0].SuggestedText);
        Assert.Null(answer.Recipe.Ingredients[1].SuggestedText);
        Assert.Null(answer.Recipe.Ingredients[2].SuggestedText);
    }

    [Fact]
    public async Task Job_SuggestionWithCups_UsesGramsPerCupForTheAmountLimit()
    {
        var reader = new FakeRecipeReader
        {
            Result = new RecipeReadResult(FakeRecipeReader.Soup with
            {
                Ingredients = [new ImportedLine("1 unknown", null, "425 cups cupmarker")],
            }, 10, 5),
        };
        await using var app = await StartAsync(reader);
        await app.WithDatabaseAsync(async database =>
        {
            database.Ingredients.Add(new Ingredient
            {
                NameNl = "cupmarker",
                NameNlNormalized = "cupmarker",
                NameEn = "cupmarker",
                NameEnNormalized = "cupmarker",
                LabelsVerified = true,
                GramsPerCup = 120,
            });
            await database.SaveChangesAsync(Token);
            return true;
        });
        using var client = app.CreateClientFor(Cook);

        var id = await client.StartTextJobAsync(ImportJobKit.ParsedText);
        await client.WaitForJobAsync(id);
        var answer = await AnswerOf(await client.JobAsync(id));

        Assert.Equal("425 cups cupmarker", answer.Recipe!.Ingredients[0].SuggestedText);
    }

    [Fact]
    public async Task Photo_WithoutASignedInMember_Gives401_AndNoJobIsMade()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClient();

        var response = await client.PostPhotosAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(reader.Photos.Snapshot());
        Assert.Equal(0, await app.WithDatabaseAsync(database => database.ImportJobs.CountAsync(Token)));
    }

    [Fact]
    public async Task Photo_Answers202AtOnce_WhileTheAiStillReads_AndTheJobEndsDoneWithTheRecipe()
    {
        var hold = new TaskCompletionSource();
        var reader = new FakeRecipeReader { Hold = hold };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var id = await client.StartJobAsync(3);
        await ImportJobKit.WaitUntilAsync(() => reader.PhotoCalls.Count == 1, "the read to start");
        var reading = (await client.JobsAsync()).Single();
        hold.SetResult();
        var done = await client.WaitForJobAsync(id);
        var read = await client.JobAsync(id);

        Assert.Equal((id, ImportJobStatus.Reading, 3), (reading.Id, reading.Status, reading.PhotoCount));
        Assert.Equal((ImportJobStatus.Done, "Tomato soup", (AiImportReason?)null), (done.Status, done.RecipeName, done.Reason));
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal("Tomato soup", (await AnswerOf(read)).Recipe!.Name);
        Assert.Equal([3], reader.PhotoCalls.Snapshot());
        Assert.Equal(3, reader.Photos.Count);
    }

    [Fact]
    public async Task Photo_WithALanguageHeader_EndsTheJobWithThatLanguage_AndWithoutOneKeepsTheReadOne()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var picked = await client.StartJobAsync(1, "nl");
        var automatic = await client.StartJobAsync(1);
        await client.WaitForJobAsync(picked);
        await client.WaitForJobAsync(automatic);

        var pickedRead = await AnswerOf(await client.JobAsync(picked));
        var automaticRead = await AnswerOf(await client.JobAsync(automatic));
        Assert.Equal("nl", pickedRead.Recipe!.Language);
        Assert.Equal("en", automaticRead.Recipe!.Language);
    }

    [Fact]
    public async Task Photo_WithALanguageHeaderThatIsNotNlOrEn_Answers400_AndNoJobIsMade()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostPhotosAsync(1, "fr");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(reader.PhotoCalls.Snapshot());
        Assert.Empty(await client.JobsAsync());
    }

    [Fact]
    public async Task Photo_NoReader_AnswersNotSetUp_AndNoJobIsMade()
    {
        await using var app = await StartAsync(null);
        using var client = app.CreateClientFor(Cook);

        var response = await client.PostPhotosAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AiImportReason.NotSetUp, (await AnswerOf(response)).Reason);
        Assert.Empty(await client.JobsAsync());
    }

    [Fact]
    public async Task Photo_BadBodies_AreRefused_AndNoJobIsMade()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);
        var photo = PhotoKit.Large();

        var jpegType = await client.PostAsync(ImportPaths.Photo, ImportJobKit.Content(photo, "image/jpeg"), Token);
        var tooBig = await client.PostAsync(ImportPaths.Photo, ImportJobKit.Content(new byte[ImportPhotos.MaxBodyBytes + 1]), Token);
        var empty = await client.PostAsync(ImportPaths.Photo, ImportJobKit.Content([]), Token);
        var notJpeg = await client.PostAsync(ImportPaths.Photo, ImportJobKit.Content(ImportPhotos.Pack(["this is not a photo"u8.ToArray()])), Token);
        var metadata = await client.PostAsync(ImportPaths.Photo, ImportJobKit.Content(ImportPhotos.Pack([JpegKit.Make(1600, 1200, extra: JpegKit.Exif())])), Token);
        var four = await client.PostPhotosAsync(ImportPhotos.MaxCount + 1);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, jpegType.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooBig.StatusCode);
        Assert.Equal(
            [HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.BadRequest],
            [empty.StatusCode, notJpeg.StatusCode, metadata.StatusCode, four.StatusCode]);
        Assert.Empty(reader.PhotoCalls.Snapshot());
        Assert.Empty(await client.JobsAsync());
    }

    [Theory]
    [InlineData(RecipeReadFailure.Unauthorized, AiImportReason.NotSetUp)]
    [InlineData(RecipeReadFailure.CreditUsedUp, AiImportReason.Paused)]
    [InlineData(RecipeReadFailure.RateLimited, AiImportReason.Busy)]
    [InlineData(RecipeReadFailure.BadAnswer, AiImportReason.Failed)]
    [InlineData(RecipeReadFailure.Unavailable, AiImportReason.Failed)]
    [InlineData(RecipeReadFailure.TimedOut, AiImportReason.TimedOut)]
    public async Task Job_WhenTheReaderFails_EndsFailedWithTheReason(RecipeReadFailure failure, AiImportReason reason)
    {
        var reader = new FakeRecipeReader { Failure = new RecipeReadException(failure, "failed") };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var id = await client.StartJobAsync();
        var job = await client.WaitForJobAsync(id);
        var read = await client.JobAsync(id);

        Assert.Equal((ImportJobStatus.Failed, reason), (job.Status, job.Reason));
        Assert.Equal(HttpStatusCode.BadRequest, read.StatusCode);
        Assert.Equal(reason, (await AnswerOf(read)).Reason);
    }

    [Fact]
    public async Task Job_AnAnswerWithNoIngredientsAndNoSteps_EndsFailedAsNoRecipe()
    {
        var reader = new FakeRecipeReader { Result = new RecipeReadResult(new ImportedRecipe("", null, null, null, null, null, [], []), 900, 20) };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var job = await client.WaitForJobAsync(await client.StartJobAsync());

        Assert.Equal((ImportJobStatus.Failed, AiImportReason.NoRecipe), (job.Status, job.Reason));
    }

    [Fact]
    public async Task Text_Answers202AtOnce_WhileTheAiStillReads_AndTheJobEndsDoneWithTheRecipe()
    {
        var hold = new TaskCompletionSource();
        var reader = new FakeRecipeReader { Hold = hold };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var id = await client.StartTextJobAsync(ImportJobKit.ParsedText);
        await ImportJobKit.WaitUntilAsync(() => reader.Texts.Count == 1, "the read to start");
        var reading = (await client.JobsAsync()).Single();
        hold.SetResult();
        var done = await client.WaitForJobAsync(id);
        var read = await client.JobAsync(id);

        Assert.Equal((id, ImportJobStatus.Reading, 0), (reading.Id, reading.Status, reading.PhotoCount));
        Assert.Null(reading.RecipeName);
        Assert.Equal((ImportJobStatus.Done, "Tomato soup", (AiImportReason?)null), (done.Status, done.RecipeName, done.Reason));
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal("Tomato soup", (await AnswerOf(read)).Recipe!.Name);
        Assert.Equal([ImportJobKit.ParsedText], reader.Texts.Snapshot());
    }

    [Theory]
    [InlineData(RecipeReadFailure.Unauthorized, AiImportReason.NotSetUp)]
    [InlineData(RecipeReadFailure.CreditUsedUp, AiImportReason.Paused)]
    [InlineData(RecipeReadFailure.RateLimited, AiImportReason.Busy)]
    [InlineData(RecipeReadFailure.BadAnswer, AiImportReason.Failed)]
    [InlineData(RecipeReadFailure.Unavailable, AiImportReason.Failed)]
    [InlineData(RecipeReadFailure.TimedOut, AiImportReason.TimedOut)]
    public async Task Text_WhenTheReaderFails_EndsDoneWithTheParserRecipeAndTheReason(RecipeReadFailure failure, AiImportReason reason)
    {
        var reader = new FakeRecipeReader { Failure = new RecipeReadException(failure, "failed") };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var id = await client.StartTextJobAsync(ImportJobKit.ParsedText);
        var job = await client.WaitForJobAsync(id);
        var read = await client.JobAsync(id);
        var answer = await AnswerOf(read);

        Assert.Equal((ImportJobStatus.Done, reason, "Parser soup"), (job.Status, job.Reason, job.RecipeName));
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal("Parser soup", answer.Recipe!.Name);
        Assert.Equal(reason, answer.Reason);
    }

    [Fact]
    public async Task Text_WhenTheProviderRefusesTheKey_LogsAnErrorThatNamesTheFix()
    {
        var reader = new FakeRecipeReader { Failure = new RecipeReadException(RecipeReadFailure.Unauthorized, "The provider answered 401") };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        await client.WaitForJobAsync(await client.StartTextJobAsync(ImportJobKit.ParsedText));

        Assert.Contains(app.Logs.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("Mistral__ApiKey", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Text_WhenTheReaderFailsAndTheParserFindsNothing_EndsFailedAsNoRecipe()
    {
        var reader = new FakeRecipeReader { Failure = new RecipeReadException(RecipeReadFailure.RateLimited, "busy") };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var id = await client.StartTextJobAsync(ImportJobKit.UnparsedText);
        var job = await client.WaitForJobAsync(id);
        var read = await client.JobAsync(id);

        Assert.Equal((ImportJobStatus.Failed, AiImportReason.NoRecipe), (job.Status, job.Reason));
        Assert.Null(job.RecipeName);
        Assert.Equal(HttpStatusCode.BadRequest, read.StatusCode);
        Assert.Equal(AiImportReason.NoRecipe, (await AnswerOf(read)).Reason);
    }

    [Fact]
    public async Task Text_AnAnswerWithNoIngredientsAndNoSteps_EndsFailedAsNoRecipe()
    {
        var reader = new FakeRecipeReader { Result = new RecipeReadResult(new ImportedRecipe("", null, null, null, null, null, [], []), 900, 20) };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var job = await client.WaitForJobAsync(await client.StartTextJobAsync(ImportJobKit.ParsedText));

        Assert.Equal((ImportJobStatus.Failed, AiImportReason.NoRecipe), (job.Status, job.Reason));
        Assert.Null(job.RecipeName);
        var stored = await app.WithDatabaseAsync(database => database.ImportJobs.Select(row => row.ResultJson).SingleAsync(Token));
        Assert.Null(stored);
    }

    [Fact]
    public async Task Text_WithALanguage_EndsTheJobWithThatLanguage_AndWithoutOneKeepsTheReadOne()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var picked = await client.StartTextJobAsync(ImportJobKit.ParsedText, "nl");
        var automatic = await client.StartTextJobAsync(ImportJobKit.ParsedText);
        await client.WaitForJobAsync(picked);
        await client.WaitForJobAsync(automatic);

        var pickedRead = await AnswerOf(await client.JobAsync(picked));
        var automaticRead = await AnswerOf(await client.JobAsync(automatic));
        Assert.Equal("nl", pickedRead.Recipe!.Language);
        Assert.Equal("en", automaticRead.Recipe!.Language);
    }

    [Fact]
    public async Task Text_WithALanguageAndAFailedRead_KeepsThePickInTheParserRecipe()
    {
        var reader = new FakeRecipeReader { Failure = new RecipeReadException(RecipeReadFailure.RateLimited, "busy") };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var id = await client.StartTextJobAsync(ImportJobKit.ParsedText, "nl");
        var job = await client.WaitForJobAsync(id);
        var answer = await AnswerOf(await client.JobAsync(id));

        Assert.Equal((ImportJobStatus.Done, AiImportReason.Busy), (job.Status, job.Reason));
        Assert.Equal("nl", answer.Recipe!.Language);
    }

    [Fact]
    public async Task Jobs_PhotosAndTextShareTheThreeWorkers()
    {
        var hold = new TaskCompletionSource();
        var reader = new FakeRecipeReader { Hold = hold };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var ids = new List<int>();
        for (var count = 0; count < 2; count++)
        {
            ids.Add(await client.StartJobAsync());
            ids.Add(await client.StartTextJobAsync(ImportJobKit.ParsedText));
        }

        await ImportJobKit.WaitUntilAsync(() => reader.PhotoCalls.Count + reader.Texts.Count == ImportJobService.Workers, "three reads to start");
        await Task.Delay(100, Token);
        Assert.Equal(ImportJobService.Workers, reader.PhotoCalls.Count + reader.Texts.Count);
        hold.SetResult();
        foreach (var id in ids)
        {
            await client.WaitForJobAsync(id);
        }

        Assert.Equal(ImportJobService.Workers, reader.MostAtOnce);
    }

    [Fact]
    public async Task Job_AnImportOfThreePhotosTakesOneOfTheTwentyImportsOfTheDay()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        for (var count = 0; count < AiImportBudget.PerMember; count++)
        {
            await client.StartJobAsync(ImportPhotos.MaxCount);
        }

        var limited = await client.PostPhotosAsync(ImportPhotos.MaxCount);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal(AiImportBudget.PerMember, (await client.JobsAsync()).Length);
    }

    [Fact]
    public async Task Jobs_AtMostThreeReadAtTheSameTime_AndTheRestWaitInOrder()
    {
        var hold = new TaskCompletionSource();
        var reader = new FakeRecipeReader { Hold = hold };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);

        var ids = new List<int>();
        for (var count = 0; count < 5; count++)
        {
            ids.Add(await client.StartJobAsync());
        }

        await ImportJobKit.WaitUntilAsync(() => reader.PhotoCalls.Count == ImportJobService.Workers, "three reads to start");
        await Task.Delay(100, Token);
        Assert.Equal(ImportJobService.Workers, reader.PhotoCalls.Count);
        hold.SetResult();
        foreach (var id in ids)
        {
            await client.WaitForJobAsync(id);
        }

        Assert.Equal(5, reader.PhotoCalls.Count);
        Assert.Equal(ImportJobService.Workers, reader.MostAtOnce);
    }

    [Fact]
    public async Task Jobs_AMemberSeesOnlyTheirOwn_AndAnotherMembersJobIsA404ToReadAndToRemove()
    {
        await using var app = await StartAsync(new FakeRecipeReader());
        using var client = app.CreateClientFor(Cook);
        using var other = app.CreateClientFor("Other cook");
        var id = await client.StartJobAsync();
        await client.WaitForJobAsync(id);

        var otherList = await other.JobsAsync();
        var read = await other.JobAsync(id);
        var remove = await other.RemoveJobAsync(id);

        Assert.Empty(otherList);
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, remove.StatusCode);
        Assert.Single(await client.JobsAsync());
    }

    [Fact]
    public async Task Remove_DeletesADoneJob_AndARunningJobIsAConflict()
    {
        var hold = new TaskCompletionSource();
        var reader = new FakeRecipeReader { Hold = hold };
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);
        var id = await client.StartJobAsync();

        var whileReading = await client.RemoveJobAsync(id);
        var readWhileReading = await client.JobAsync(id);
        hold.SetResult();
        await client.WaitForJobAsync(id);
        var removed = await client.RemoveJobAsync(id);

        Assert.Equal(HttpStatusCode.Conflict, whileReading.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, readWhileReading.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Empty(await client.JobsAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await client.RemoveJobAsync(id)).StatusCode);
    }

    [Fact]
    public async Task Job_ThatStillReadsAfterARestart_IsStoppedAfter180Seconds_ButAJobTheQueueHoldsIsNot()
    {
        var hold = new TaskCompletionSource();
        var reader = new FakeRecipeReader { Hold = hold };
        var (app, client, userId) = await StartSignedInAsync(reader);
        await using var _ = app;
        using var __ = client;
        var held = await client.StartJobAsync();
        var orphan = await AddOrphanJobAsync(app, userId);

        app.Clock.Advance(TimeSpan.FromSeconds(179));
        var early = await client.JobsAsync();
        app.Clock.Advance(TimeSpan.FromSeconds(2));
        var late = await client.JobsAsync();

        Assert.All(early, job => Assert.Equal(ImportJobStatus.Reading, job.Status));
        Assert.Equal(ImportJobStatus.Reading, late.Single(job => job.Id == held).Status);
        var stopped = late.Single(job => job.Id == orphan);
        Assert.Equal((ImportJobStatus.Failed, AiImportReason.Stopped), (stopped.Status, stopped.Reason));
        hold.SetResult();
    }

    [Fact]
    public async Task Job_ThatStillReadsAfterARestart_GetsTheFailedPushWhenItIsEnded()
    {
        var (app, client, userId) = await StartSignedInAsync(new FakeRecipeReader());
        await using var _ = app;
        using var __ = client;
        await client.SubscribeAsync(Subscription(Endpoint + "-phone"));
        var orphan = await AddOrphanJobAsync(app, userId);

        app.Clock.Advance(TimeSpan.FromSeconds(181));
        var job = Assert.Single(await client.JobsAsync());

        Assert.Equal((orphan, ImportJobStatus.Failed, AiImportReason.Stopped), (job.Id, job.Status, job.Reason));
        var push = Assert.Single(app.Push.Sent.Snapshot());
        Assert.Equal(Endpoint + "-phone", push.Target.Endpoint);
        Assert.Equal(("Import failed", "Open RSipe to see why."), (push.Title, push.Body));
    }

    [Fact]
    public async Task TextJob_ThatStillReadsAfterARestart_EndsDoneWithTheParserRecipeAndStopped()
    {
        var (app, client, userId) = await StartSignedInAsync(new FakeRecipeReader());
        await using var _ = app;
        using var __ = client;
        var orphan = await AddOrphanTextJobAsync(app, userId, ImportJobKit.ParsedText);

        app.Clock.Advance(TimeSpan.FromSeconds(181));
        var job = Assert.Single(await client.JobsAsync());
        var read = await client.JobAsync(orphan);
        var answer = await AnswerOf(read);

        Assert.Equal((orphan, ImportJobStatus.Done, AiImportReason.Stopped), (job.Id, job.Status, job.Reason));
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal("Parser soup", answer.Recipe!.Name);
        Assert.Equal(AiImportReason.Stopped, answer.Reason);
    }

    [Fact]
    public async Task TextJob_ThatStillReadsAfterARestart_GetsTheDonePushWithTheParserName()
    {
        var (app, client, userId) = await StartSignedInAsync(new FakeRecipeReader());
        await using var _ = app;
        using var __ = client;
        await client.SubscribeAsync(Subscription(Endpoint + "-phone"));
        await AddOrphanTextJobAsync(app, userId, ImportJobKit.ParsedText);

        app.Clock.Advance(TimeSpan.FromSeconds(181));
        await client.JobsAsync();

        var push = Assert.Single(app.Push.Sent.Snapshot());
        Assert.Equal(Endpoint + "-phone", push.Target.Endpoint);
        Assert.Equal(("Recipe ready to check", "Parser soup"), (push.Title, push.Body));
    }

    [Fact]
    public async Task TextJob_ThatStillReadsAfterARestart_WithNothingTheParserFound_EndsFailedAsNoRecipe()
    {
        var (app, client, userId) = await StartSignedInAsync(new FakeRecipeReader());
        await using var _ = app;
        using var __ = client;
        var orphan = await AddOrphanTextJobAsync(app, userId, ImportJobKit.UnparsedText);

        app.Clock.Advance(TimeSpan.FromSeconds(181));
        var job = Assert.Single(await client.JobsAsync());

        Assert.Equal((orphan, ImportJobStatus.Failed, AiImportReason.NoRecipe), (job.Id, job.Status, job.Reason));
    }

    [Fact]
    public async Task Sweep_DeletesDoneAndFailedJobs30DaysAfterTheyFinished_AndKeepsTheRest()
    {
        var hold = new TaskCompletionSource();
        var reader = new FakeRecipeReader { Hold = hold };
        var (app, client, userId) = await StartSignedInAsync(reader);
        await using var _ = app;
        using var __ = client;
        var reading = await client.StartJobAsync();
        var now = app.Clock.GetUtcNow().UtcDateTime;
        var ids = await app.WithDatabaseAsync(async database =>
        {
            var rows = new[]
            {
                new ImportJob { UserId = userId, Status = ImportJobStatus.Done, ResultJson = "{}", CreatedAt = now.AddDays(-31), FinishedAt = now.AddDays(-30).AddMinutes(-1) },
                new ImportJob { UserId = userId, Status = ImportJobStatus.Failed, Reason = AiImportReason.Failed, CreatedAt = now.AddDays(-31), FinishedAt = now.AddDays(-30).AddMinutes(-1) },
                new ImportJob { UserId = userId, Status = ImportJobStatus.Done, ResultJson = "{}", CreatedAt = now.AddDays(-30), FinishedAt = now.AddDays(-30).AddMinutes(1) },
            };
            database.ImportJobs.AddRange(rows);
            await database.SaveChangesAsync(Token);
            return rows.Select(row => row.Id).ToArray();
        });

        await app.Services.GetRequiredService<ImportJobSweepService>().SweepOnceAsync(Token);

        var left = (await client.JobsAsync()).Select(job => job.Id).Order().ToArray();
        Assert.Equal(new[] { reading, ids[2] }.Order(), left);
        hold.SetResult();
    }

    [Fact]
    public async Task Photo_NothingIsWrittenToTheDataFolder_AndNeitherTheLogNorTheJobHoldsThePhoto()
    {
        var reader = new FakeRecipeReader();
        await using var app = await StartAsync(reader);
        using var client = app.CreateClientFor(Cook);
        var photo = PhotoKit.Large();

        await client.WaitForJobAsync(await client.StartJobAsync());

        Assert.False(Directory.Exists(app.PhotoFolder) && Directory.EnumerateFileSystemEntries(app.PhotoFolder, "*", SearchOption.AllDirectories).Any());
        var marker = Convert.ToBase64String(photo.AsSpan(0, 24));
        Assert.DoesNotContain(app.Logs.Lines, line => line.Contains(marker, StringComparison.Ordinal));
        var stored = await app.WithDatabaseAsync(database => database.ImportJobs.Select(job => job.ResultJson + job.RecipeName).SingleAsync(Token));
        Assert.DoesNotContain(marker, stored, StringComparison.Ordinal);
        Assert.Contains(app.Logs.Lines, line => line.Contains("Import job", StringComparison.Ordinal) && line.Contains("read, 2100 tokens in, 410 out", StringComparison.Ordinal));
    }
}
