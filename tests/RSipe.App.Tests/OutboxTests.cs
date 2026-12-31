using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Accounts;
using RSipe.Lib.Import;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;
using RSipe.Lib.Timers;

namespace RSipe.App.Tests;

/// <summary>A save kept on the device (docs/features/offline-drafts.md): what is sent, and what the device keeps.</summary>
public sealed class OutboxTests
{
    private readonly OutboxKit _kit = new();

    [Fact]
    public async Task SendAsync_NewRecipe_GoesOnUnderTheServersId()
    {
        var id = _kit.Keep("Soup");
        _kit.Shopping.Set(id, 4);
        _kit.GuestRules.Opened(id, GuestRulesStore.FiltersMarker);
        (int Old, int New)? created = null;
        _kit.Outbox.Created += (old, sent) => created = (old, sent);

        var result = await _kit.Outbox.SendAsync(id);

        Assert.True(id < 0);
        Assert.True(result.IsOk);
        var (method, _, save) = Assert.Single(_kit.Server.Sent);
        Assert.Equal(HttpMethod.Post, method);
        Assert.NotNull(save.CreateKey);
        Assert.Empty(_kit.Store.All);
        Assert.Equal(OutboxKit.FakeServer.NewId, _kit.Store.SentAs(id));
        Assert.Equal((id, OutboxKit.FakeServer.NewId), created);
        Assert.Equal(OutboxKit.FakeServer.NewId, Assert.Single(_kit.Shopping.Picks).RecipeId);
        Assert.Equal(GuestRulesStore.FiltersMarker, _kit.GuestRules.MarkerOf(OutboxKit.FakeServer.NewId));
    }

    [Fact]
    public async Task KeepMineAsync_AfterAConflict_SendsTheDeviceVersionOnTheServersOne()
    {
        var id = _kit.Keep("Tomato soup", 7, version: 2);
        _kit.Server.Answers.Enqueue(HttpStatusCode.Conflict);
        await _kit.Outbox.SendAsync(id);
        _kit.Server.Recipe = RecipeKit.Details(7, version: 5);

        var result = await _kit.Outbox.KeepMineAsync(id);

        Assert.True(result.IsOk);
        Assert.Equal(5, _kit.Server.Sent[^1].Save.Version);
        Assert.Equal("Tomato soup", _kit.Server.Sent[^1].Save.Name);
        Assert.Empty(_kit.Store.All);
    }

    [Fact]
    public async Task KeepOtherAsync_AfterAConflict_DropsTheDeviceVersionAndItsPhoto()
    {
        var id = _kit.Keep("Tomato soup", 7, version: 2);
        _kit.Server.Answers.Enqueue(HttpStatusCode.Conflict);
        await _kit.Outbox.SendAsync(id);
        await _kit.Photos.KeepAsync(id, 7, "1", 800, 600);

        await _kit.Outbox.KeepOtherAsync(id);

        Assert.Empty(_kit.Store.All);
        Assert.Empty(_kit.Photos.All);
        Assert.Empty(_kit.Files.Kept);
    }

    [Fact]
    public async Task SendPhotosAsync_ForANewRecipe_SendsThePhotoAfterTheRecipeIsThere()
    {
        var id = _kit.Keep("Soup");
        await _kit.Photos.KeepAsync(id, 7, "1", 800, 600);

        await _kit.Outbox.SendPhotosAsync();
        Assert.Empty(_kit.Files.Uploaded);

        await _kit.Outbox.SendAsync(id);

        await OutboxKit.WaitFor(() => _kit.Photos.All.Count == 0);
        Assert.Equal(PhotoPaths.Upload(OutboxKit.FakeServer.NewId, PhotoKind.Dish), Assert.Single(_kit.Files.Uploaded));
        Assert.Empty(_kit.Files.Kept);
    }

    [Theory]
    [InlineData("400\t", 1, true)]
    [InlineData("404\t", 0, false)]
    [InlineData("500\t", 1, false)]
    [InlineData("413\t", 1, true)]
    [InlineData("415\t", 1, true)]
    public async Task SendPhotosAsync_WhenTheUploadFails_KeepsWhatCanStillLand(string answer, int left, bool refused)
    {
        await _kit.Photos.KeepAsync(7, 7, "1", 800, 600);
        _kit.Files.Answer = answer;

        await _kit.Outbox.SendPhotosAsync();

        Assert.Equal(left, _kit.Photos.All.Count);
        Assert.Equal(refused, _kit.Photos.All.Any(photo => photo.Refused));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SendPhotosAsync_AfterALimitOrAFailedRead_KeepsThePhotoAndWaits(bool readFails)
    {
        await _kit.Photos.KeepAsync(7, 7, "1", 800, 600);
        _kit.Files.ReadFails = readFails;
        _kit.Files.Answer = "429\t";
        await _kit.Outbox.SendPhotosAsync();
        var uploads = _kit.Files.Uploaded.Count;
        _kit.Files.ReadFails = false;
        _kit.Files.Answer = "500\t";

        await _kit.Outbox.SendPhotosAsync();

        Assert.False(Assert.Single(_kit.Photos.All).Refused);
        Assert.Equal(uploads, _kit.Files.Uploaded.Count);
        _kit.Clock.Advance(Outbox.PhotoPause);
        await OutboxKit.WaitFor(() => _kit.Files.Uploaded.Count > uploads);
    }

    [Fact]
    public async Task SendPhotosAsync_ForAPhotoKeptWhileItsRecipeLanded_SendsItToTheServersId()
    {
        var id = _kit.Keep("Soup");
        await _kit.Outbox.SendAsync(id);
        await _kit.Photos.KeepAsync(id, 7, "1", 800, 600);

        await _kit.Outbox.SendPhotosAsync();

        Assert.Equal(PhotoPaths.Upload(OutboxKit.FakeServer.NewId, PhotoKind.Dish), Assert.Single(_kit.Files.Uploaded));
        Assert.Empty(_kit.Photos.All);
    }

    [Fact]
    public async Task SendPhotosAsync_WhenOnePhotoCantBeRead_StillSendsTheOthers()
    {
        await _kit.Photos.KeepAsync(7, 7, "1", 800, 600);
        await _kit.Photos.KeepAsync(8, 7, "2", 800, 600);
        _kit.Files.Unreadable = _kit.Photos.All[0].Key;

        await _kit.Outbox.SendPhotosAsync();

        Assert.Equal(7, Assert.Single(_kit.Photos.All).RecipeId);
        Assert.Equal(PhotoPaths.Upload(8, PhotoKind.Dish), Assert.Single(_kit.Files.Uploaded));
    }

    [Fact]
    public async Task SendPhotosAsync_WhileTheListReloads_HoldsUpNoPhotoCall()
    {
        await _kit.Photos.KeepAsync(7, 7, "1", 800, 600);
        _kit.Server.HeldReads = new TaskCompletionSource();
        var send = _kit.Outbox.SendPhotosAsync();
        await OutboxKit.WaitFor(() => _kit.Server.HasRead(RecipePaths.Recipes));

        Assert.True(_kit.Outbox.AfterPhotoSendsAsync(() => Task.FromResult(true)).IsCompletedSuccessfully);

        _kit.Server.HeldReads.SetResult();
        await send;
    }

    [Fact]
    public async Task RemoveWaitingPhotoAsync_WithNoneForTheRecipe_DoesNotWaitForAnotherUpload()
    {
        await _kit.Photos.KeepAsync(7, 7, "1", 800, 600);
        _kit.Files.Slow = new TaskCompletionSource<string>();
        var send = _kit.Outbox.SendPhotosAsync();
        await OutboxKit.WaitFor(() => _kit.Files.Uploaded.Count == 1);

        Assert.True(_kit.Outbox.RemoveWaitingPhotoAsync(8).IsCompletedSuccessfully);

        _kit.Files.Slow.SetResult(_kit.Files.Answer);
        await send;
    }

    [Fact]
    public async Task RemoveWaitingPhotoAsync_WhileThePhotoIsSent_WaitsForTheUpload()
    {
        await _kit.Photos.KeepAsync(7, 7, "1", 800, 600);
        _kit.Files.Slow = new TaskCompletionSource<string>();
        var send = _kit.Outbox.SendPhotosAsync();
        await OutboxKit.WaitFor(() => _kit.Files.Uploaded.Count == 1);

        var removal = _kit.Outbox.RemoveWaitingPhotoAsync(7);
        Assert.False(removal.IsCompleted);
        _kit.Files.Slow.SetResult(_kit.Files.Answer);
        await removal;
        await send;

        Assert.Empty(_kit.Photos.All);
    }

    [Fact]
    public async Task KeepAsync_WhenTheBrowserRefuses_KeepsNothing()
    {
        _kit.Files.Refuses = true;

        var kept = await _kit.Photos.KeepAsync(7, 7, "1", 800, 600);

        Assert.False(kept);
        Assert.Empty(_kit.Photos.All);
    }

    [Fact]
    public async Task KeepMineAsync_WhenTheSendIsRefused_TheOpenEditorSavesOnTheServersVersion()
    {
        var id = _kit.Keep("Tomato soup", 7, version: 2);
        _kit.Editor.KeptAs(id);
        _kit.Server.Answers.Enqueue(HttpStatusCode.Conflict);
        await _kit.Outbox.SendAsync(id);
        _kit.Server.Recipe = RecipeKit.Details(7, version: 5);
        _kit.Server.Answers.Enqueue(HttpStatusCode.BadRequest);

        await _kit.Outbox.KeepMineAsync(id);

        Assert.Equal(DeviceProblem.Refused, _kit.Store.Find(id)!.Problem);
        Assert.Equal(5, _kit.Editor.Version);
    }

    [Theory]
    [InlineData(null, DeviceProblem.Gone)]
    [InlineData(5, DeviceProblem.Changed)]
    public async Task KeepMineAsync_WhenTheRecipeIsGoneOrChangedAgain_KeepsTheSave(int? serverVersion, DeviceProblem problem)
    {
        var id = _kit.Keep("Tomato soup", 7, version: 2);
        _kit.Server.Answers.Enqueue(HttpStatusCode.Conflict);
        await _kit.Outbox.SendAsync(id);
        // Without a recipe the read answers 404.
        if (serverVersion is { } version)
        {
            _kit.Server.Recipe = RecipeKit.Details(7, version: version);
            _kit.Server.Answers.Enqueue(HttpStatusCode.Conflict);
        }

        await _kit.Outbox.KeepMineAsync(id);

        Assert.Equal(problem, _kit.Store.Find(id)!.Problem);
        Assert.True(_kit.Store.Find(id)!.IsUnsent);
    }

    [Fact]
    public async Task SendAsync_Refused_AfterAnotherTabPutTheSaveOnANewerVersion_SendsItAgain()
    {
        var id = _kit.Keep("Tomato soup", 7, version: 2);
        _kit.Server.Answers.Enqueue(HttpStatusCode.Conflict);
        _kit.Server.DuringCall = () =>
        {
            _kit.Server.DuringCall = null;
            var recipe = _kit.Store.Find(id)!;
            recipe.Version = 3;
            _kit.Store.Put(recipe);
        };

        var result = await _kit.Outbox.SendAsync(id);

        Assert.True(result.IsOk);
        Assert.Equal(3, _kit.Server.Sent[^1].Save.Version);
    }

    [Fact]
    public async Task GetAsync_ForARefusedSaveOfARecipeGoneFromTheServer_ShowsWhatTheDeviceKeeps()
    {
        var id = _kit.Keep("Tomato soup", 7, version: 2);
        _kit.Server.Answers.Enqueue(HttpStatusCode.BadRequest);
        await _kit.Outbox.SendAsync(id);

        var result = await _kit.Copies.GetAsync(id);

        Assert.Equal("Tomato soup", result.Value?.Name);
        Assert.Equal(DeviceProblem.Gone, _kit.Store.Find(id)!.Problem);
    }

    [Fact]
    public async Task SendPhotosAsync_OfAnotherMember_SendsNothing()
    {
        await _kit.Photos.KeepAsync(7, 8, "1", 800, 600);

        await _kit.Outbox.SendPhotosAsync();

        Assert.Empty(_kit.Files.Uploaded);
    }

    [Fact]
    public async Task SendAsync_NewRecipe_MovesTheCookingPlaceAndTheTimers()
    {
        var id = _kit.Keep("Soup");
        _kit.Cooking.Begin(id, version: 0, servings: 4, variation: 0);
        await _kit.Timers.StartAsync(new TimerKey(id, 0, 0), "Soup", 5);
        _kit.Server.AnswerVersion = 2;

        await _kit.Outbox.SendAsync(id);

        Assert.NotNull(_kit.Cooking.Find(OutboxKit.FakeServer.NewId, version: 2, variation: 0));
        Assert.NotNull(_kit.Timers.Find(new TimerKey(OutboxKit.FakeServer.NewId, 0, 0)));
        Assert.Null(_kit.Timers.Find(new TimerKey(id, 0, 0)));
    }

    [Fact]
    public async Task SendAsync_NoAnswer_SendsTheSameCreateAgain()
    {
        var id = _kit.Keep("Soup");
        _kit.Server.Answers.Enqueue(null);

        var first = await _kit.Outbox.SendAsync(id);
        var second = await _kit.Outbox.SendAsync(id);

        Assert.False(first.IsOk);
        Assert.True(second.IsOk);
        Assert.Equal(2, _kit.Server.Sent.Count);
        Assert.Equal(_kit.Server.Sent[0].Save.CreateKey, _kit.Server.Sent[1].Save.CreateKey);
    }

    [Fact]
    public async Task SendAsync_SavedAgainAfterNoAnswer_SendsTheOldBodyFirst_ThenTheNewOnTheFirstVersion()
    {
        var id = _kit.Keep("Soup");
        _kit.Server.Answers.Enqueue(null);
        await _kit.Outbox.SendAsync(id);
        _kit.Keep("Tomato soup", id);

        await _kit.Outbox.SendAsync(id);

        Assert.Equal(["Soup", "Soup", "Tomato soup"], _kit.Server.Sent.Select(sent => sent.Save.Name));
        Assert.Equal(HttpMethod.Put, _kit.Server.Sent[2].Method);
        Assert.Equal(1, _kit.Server.Sent[2].Save.Version);
        Assert.Empty(_kit.Store.All);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, DeviceProblem.Refused)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, DeviceProblem.TooLarge)]
    [InlineData(HttpStatusCode.Conflict, DeviceProblem.Changed)]
    [InlineData(HttpStatusCode.NotFound, DeviceProblem.Gone)]
    public async Task SendAsync_Refused_KeepsTheSaveAndSendsItNoMore(HttpStatusCode status, DeviceProblem problem)
    {
        var id = _kit.Keep("Soup", id: 7, version: 3);
        _kit.Server.Answers.Enqueue(status);

        await _kit.Outbox.SendAsync(id);
        await _kit.Outbox.SendAllAsync();

        Assert.Single(_kit.Server.Sent);
        var kept = Assert.Single(_kit.Store.All);
        Assert.Equal(problem, kept.Problem);
        Assert.Equal("Soup", kept.Queued?.Name);
        Assert.False(kept.IsWaiting);
    }

    [Fact]
    public async Task SendAsync_SavedDuringTheCall_SendsTheNewerOneToo()
    {
        var id = _kit.Keep("Soup", id: 7, version: 3);
        _kit.Server.DuringCall = () => _kit.Keep("Tomato soup", id, version: 3);

        await _kit.Outbox.SendAsync(id);

        Assert.Equal(["Soup", "Tomato soup"], _kit.Server.Sent.Select(sent => sent.Save.Name));
        Assert.Equal([3, 4], _kit.Server.Sent.Select(sent => sent.Save.Version));
        Assert.Empty(_kit.Store.All);
    }

    // The connection drops right after the save: the fetch that follows fails, and the copy must hold the saved version still,
    // so the next offline edit starts from it.
    [Fact]
    public async Task SendAsync_Landed_TheCopyHasTheSavedVersion_AlsoWhenTheFetchFails()
    {
        _kit.Server.Recipe = RecipeKit.Details(7, version: 3);
        await _kit.Copies.RefreshAsync(7);
        _kit.Server.Recipe = null;
        _kit.Server.ReadStatus = HttpStatusCode.ServiceUnavailable;
        var id = _kit.Keep("Tomato soup", id: 7, version: 3);

        await _kit.Outbox.SendAsync(id);
        _kit.Status.Unreachable = true;

        var copy = await _kit.Copies.GetAsync(7);
        Assert.Equal((true, "Tomato soup", 4), (copy.FromCopy, copy.Value!.Name, copy.Value.Version));
    }

    [Fact]
    public async Task SendAsync_Unreachable_CallsNothing()
    {
        var id = _kit.Keep("Soup");
        _kit.Status.Unreachable = true;

        var result = await _kit.Outbox.SendAsync(id);

        Assert.False(result.IsOk);
        Assert.Empty(_kit.Server.Sent);
        Assert.True(Assert.Single(_kit.Store.All).IsWaiting);
    }

    [Fact]
    public async Task SendAllAsync_SendsTheOldestSaveFirst()
    {
        _kit.Keep("Soup", id: 7, version: 1);
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        _kit.Keep("Bread", id: 8, version: 1);
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        _kit.Keep("Tomato soup", id: 7, version: 1);

        await _kit.Outbox.SendAllAsync();

        Assert.Equal(["Bread", "Tomato soup"], _kit.Server.Sent.Select(sent => sent.Save.Name));
    }

    [Fact]
    public async Task SendAllAsync_TooManyNewRecipes_StillSendsEdits_AndSendsTheNewOneAfterTheWait()
    {
        _kit.Keep("Soup");
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        _kit.Keep("Bread", id: 8, version: 1);
        _kit.Server.Answers.Enqueue(HttpStatusCode.TooManyRequests);
        _kit.Server.RetryAfter = TimeSpan.FromHours(1);

        await _kit.Outbox.SendAllAsync();
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        await _kit.Outbox.SendAllAsync();

        Assert.Equal(["Soup", "Bread"], _kit.Server.Sent.Select(sent => sent.Save.Name));

        // The retry sends it by itself once the wait is over.
        _kit.Clock.Advance(TimeSpan.FromHours(1));
        await OutboxKit.WaitFor(() => _kit.Server.Sent.Count == 3);

        Assert.Equal("Soup", _kit.Server.Sent[2].Save.Name);
    }

    [Fact]
    public async Task SendAsync_NewRecipeDuringTheWait_AnswersTooManyWithTheTimeLeft()
    {
        _kit.Keep("Soup");
        _kit.Server.Answers.Enqueue(HttpStatusCode.TooManyRequests);
        _kit.Server.RetryAfter = TimeSpan.FromHours(1);
        await _kit.Outbox.SendAllAsync();
        _kit.Clock.Advance(TimeSpan.FromMinutes(20));
        var id = _kit.Keep("Stew");

        var result = await _kit.Outbox.SendAsync(id);

        Assert.Equal((ApiOutcome.TooMany, TimeSpan.FromMinutes(40)), (result.Outcome, result.RetryAfter));
        Assert.Single(_kit.Server.Sent);
    }

    [Fact]
    public async Task SendAsync_ResentCreate_GoesOnFromTheFirstVersion()
    {
        var id = _kit.Keep("Soup");
        _kit.Editor.KeptAs(id);
        _kit.Server.Answers.Enqueue(null);
        await _kit.Outbox.SendAsync(id);
        _kit.Server.AnswerVersion = 4;

        await _kit.Outbox.SendAsync(id);

        Assert.Equal(1, _kit.Editor.Version);
    }

    [Fact]
    public async Task SendAsync_SentByAnotherTabDuringTheCall_StillTellsThePage()
    {
        var id = _kit.Keep("Soup");
        _kit.Server.DuringCall = () =>
        {
            _kit.Store.MarkSent(id, OutboxKit.FakeServer.NewId);
            _kit.Store.Remove(OutboxKit.FakeServer.NewId);
        };
        var created = false;
        _kit.Outbox.Created += (_, _) => created = true;

        await _kit.Outbox.SendAsync(id);

        Assert.True(created);
    }

    [Fact]
    public async Task SendAllAsync_DuringLandedSave_WaitsForTheStoreCleanup()
    {
        var id = _kit.Keep("Soup");
        var landedWrite = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var hold = true;
        void OnChanged()
        {
            if (!hold || _kit.Store.Find(id) is not { IsEmpty: true })
                return;

            hold = false;
            landedWrite.SetResult();
            release.Wait(TimeSpan.FromSeconds(15));
        }
        _kit.Store.Changed += OnChanged;
        var send = Task.Run(() => _kit.Outbox.SendAsync(id));
        try
        {
            await landedWrite.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);

            var concurrent = _kit.Outbox.SendAllAsync();

            Assert.False(concurrent.IsCompleted, "A concurrent send must wait until the landed save has left the store.");
            release.Set();
            await Task.WhenAll(send, concurrent);
            Assert.Single(_kit.Server.Sent);
            Assert.Empty(_kit.Store.All);
        }
        finally
        {
            release.Set();
            _kit.Store.Changed -= OnChanged;
        }
    }

    [Fact]
    public async Task Start_WhenTheConnectionIsBack_SendsAndReadsTheList()
    {
        _kit.Status.Unreachable = true;
        _kit.Keep("Soup");
        _kit.Outbox.Start();

        _kit.Status.Set(unreachable: false);

        await WaitFor.Async(() => _kit.Server.HasRead(RecipePaths.Recipes) && _kit.Server.Sent.Count == 1 && _kit.Store.All.Count == 0,
            "the reconnect to send the save and read the list");
        Assert.Single(_kit.Server.Sent);
        Assert.Empty(_kit.Store.All);
    }

    [Fact]
    public async Task SendAsync_AFailedSend_IsSentAgainAfterTheDelay()
    {
        var id = _kit.Keep("Soup");
        _kit.Server.Answers.Enqueue(null);
        await _kit.Outbox.SendAsync(id);

        _kit.Clock.Advance(Outbox.RetryDelay);

        await OutboxKit.WaitFor(() => _kit.Store.All.Count == 0);
        Assert.Equal(2, _kit.Server.Sent.Count);
    }

    [Fact]
    public async Task Start_ConnectionBackRightAfterAFailedSend_LeavesItToTheRetry()
    {
        _kit.Outbox.Start();
        await OutboxKit.WaitFor(() => _kit.Server.HasRead(RecipePaths.Ingredients));
        var id = _kit.Keep("Soup");
        _kit.Server.Answers.Enqueue(null);
        await _kit.Outbox.SendAsync(id);

        _kit.Status.Set(unreachable: true);
        _kit.Status.Set(unreachable: false);

        await OutboxKit.WaitFor(() => _kit.Server.HasRead(RecipePaths.Recipes));
        Assert.Single(_kit.Server.Sent);
    }

    [Fact]
    public async Task Start_BeforeTheServerNamedTheMember_SendsNothingUntilItDid()
    {
        var kit = new OutboxKit(signedIn: false);
        kit.Keep("Soup");
        kit.Outbox.Start();
        kit.Status.Set(unreachable: true);
        kit.Status.Set(unreachable: false);

        Assert.False(await kit.Outbox.SendAllAsync());
        Assert.Empty(kit.Server.Sent);
        kit.Account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));

        // The list follows the reconnect, which came before the member was known.
        await OutboxKit.WaitFor(() => kit.Server.HasRead(RecipePaths.Recipes));
        Assert.Single(kit.Server.Sent);
    }

    [Fact]
    public async Task Start_WithoutKeptGramsPerCup_FetchesThemAlthoughTheListIsNew()
    {
        _kit.Kept.Keep([new IngredientName(1, "linzen", null, null, null)]);

        _kit.Outbox.Start();

        await OutboxKit.WaitFor(() => _kit.Server.HasRead(ImportPaths.GramsPerCup));
    }

    [Fact]
    public void IsOld_ADayAfterTheFetch_IsTrue()
    {
        Assert.True(_kit.Kept.IsOld);

        _kit.Kept.Keep([new IngredientName(1, "linzen", null, null, null)]);
        _kit.Kept.Keep([new GramsPerCup(1, 200)]);
        Assert.False(_kit.Kept.IsOld);

        _kit.Clock.Advance(KeptIngredients.MaxAge + TimeSpan.FromMinutes(1));
        Assert.True(_kit.Kept.IsOld);
    }

    [Fact]
    public async Task GramsPerCupAsync_WhenTheCallFails_GivesTheKeptOnes()
    {
        var kept = RecipeKit.Kept();
        kept.Keep([new GramsPerCup(1, 200)]);
        var server = new OutboxKit.FakeServer { ReadStatus = HttpStatusCode.InternalServerError };
        var http = FakeFetch.Client(server);
        var api = new ImportApi(http, NullLogger<ImportApi>.Instance, new OutboxKit.FakeStatus(), kept);

        var result = await api.GramsPerCupAsync();

        Assert.True(server.HasRead(ImportPaths.GramsPerCup));
        Assert.True(result is { Outcome: ApiOutcome.Ok, FromCopy: true });
        Assert.Equal(200, Assert.Single(result.Value!).Grams);
    }

    [Fact]
    public void KeepTyping_AnotherNewRecipe_DropsTheLastOnesImportJob()
    {
        _kit.Store.Put(new DeviceRecipe { Id = DeviceRecipe.Typing, Form = StoredForm.Of(new RecipeDraft()), ImportJobId = 5 });
        _kit.Editor.StartNew();
        _kit.Editor.Draft!.Name = "Soup";

        _kit.Outbox.KeepTyping();

        Assert.Null(_kit.Store.Find(DeviceRecipe.Typing)!.ImportJobId);
    }

    [Fact]
    public void Discard_WithASaveWaiting_DropsOnlyTheTyping()
    {
        var id = _kit.Keep("Soup", id: 7, version: 3);
        _kit.Editor.KeptAs(id);
        _kit.Editor.Draft!.Name = "Soup, half typed";
        _kit.Outbox.KeepTyping();
        Assert.Equal("Soup", _kit.Store.Find(id)!.Form.Name);
        Assert.Equal("Soup, half typed", _kit.Store.Find(id)!.Typed?.Name);

        _kit.Outbox.Discard(id);

        var kept = Assert.Single(_kit.Store.All);
        Assert.Null(kept.Typed);
        Assert.Equal("Soup", kept.Queued?.Name);
    }

    [Fact]
    public void KeepTyping_AfterAnotherTabSentTheNewRecipe_KeepsItUnderTheServersId()
    {
        var id = _kit.Keep("Soup");
        _kit.Editor.KeptAs(id);
        _kit.Store.MarkSent(id, OutboxKit.FakeServer.NewId);
        _kit.Editor.Draft!.Name = "Tomato soup";

        _kit.Outbox.KeepTyping();

        Assert.Null(_kit.Store.Find(id));
        Assert.Equal("Tomato soup", _kit.Store.Find(OutboxKit.FakeServer.NewId)?.Typed?.Name);
    }

    [Fact]
    public void KeepTyping_SurvivesAReload_AndDiscardDropsIt()
    {
        _kit.Editor.StartNew();
        _kit.Editor.Draft!.Name = "Half a soup";

        _kit.Outbox.KeepTyping();
        var reloaded = RecipeKit.Device(_kit.Storage);

        Assert.Equal("Half a soup", reloaded.Find(DeviceRecipe.Typing)?.Form.Name);
        _kit.Outbox.Discard(id: null);
        Assert.Empty(_kit.Store.All);
    }

    [Fact]
    public void Keep_AfterTyping_TakesTheTypedRecipesPlace()
    {
        _kit.Editor.StartNew();
        _kit.Editor.Draft!.Name = "Soup";
        _kit.Outbox.KeepTyping();
        var key = _kit.Store.Find(DeviceRecipe.Typing)!.CreateKey;

        var id = _kit.Keep("Soup");

        var kept = Assert.Single(_kit.Store.All);
        Assert.Equal(id, kept.Id);
        Assert.Equal(key, kept.CreateKey);
    }

    [Fact]
    public void Keep_ForARecipeWithACookingPlace_DropsThePlace()
    {
        _kit.Cooking.Begin(7, version: 3, servings: 4, variation: 0);

        _kit.Keep("Soup", id: 7, version: 3);

        Assert.Null(_kit.Cooking.Find(7, version: 3, variation: 0));
    }
}
