using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The editor's side of an import: the draft the editor holds, and the summary sentence.</summary>
public sealed class ImportClientTests
{
    private static readonly IngredientName Flour = new(1, "bloem", null, "flour", null);

    private static ImportDraft Imported(int? readyIn = null, ImportReport? report = null) => new(
        "Pannenkoeken", "Lekker", 4, readyIn, SourceKind.Website, "example.com", "https://example.com/p",
        [
            new ImportDraftLine(1.5m, Unit.Gram, Flour, "", "Beslag", "gezeefd", false),
            new ImportDraftLine(null, Unit.None, null, "een snufje iets", null, "", true),
        ],
        ["Meng alles.", "Bak."],
        report ?? new ImportReport(2, 2, 0, 0));

    [Fact]
    public void StartImported_Draft_HoldsTheValuesAndTheMarks()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("nl-NL");
        try
        {
            var editor = new RecipeEditor();

            editor.StartImported(Imported(readyIn: 30));

            var draft = editor.Draft!;
            Assert.Equal("Pannenkoeken", draft.Name);
            Assert.Equal("4", draft.YieldText);
            Assert.Equal("30", draft.ReadyInText);
            Assert.Equal(SourceKind.Website, draft.Source);
            Assert.Equal("example.com", draft.SourceName);
            Assert.Equal("https://example.com/p", draft.SourceLink);
            Assert.Equal("1,5", draft.Lines[0].AmountText);
            Assert.Equal("gezeefd", draft.Lines[0].Note);
            Assert.False(draft.Lines[0].ToCheck);
            Assert.Equal("", draft.Lines[1].AmountText);
            Assert.Equal("een snufje iets", draft.Lines[1].NewName);
            Assert.True(draft.Lines[1].ToCheck);
            Assert.Equal(["Meng alles.", "Bak."], draft.Steps.Select(step => step.Text));
            Assert.NotNull(draft.Import);
            Assert.Null(editor.Id);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void StartImported_NoTime_LeavesReadyInToFollowTheSteps()
    {
        var editor = new RecipeEditor();

        editor.StartImported(Imported(readyIn: null));

        Assert.Equal("", editor.Draft!.ReadyInText);
    }

    [Fact]
    public void TakeImportJob_ReturnsTheJobOnce_AndNothingForOtherDrafts()
    {
        var editor = new RecipeEditor();

        editor.StartImported(Imported(), importJobId: 7);

        Assert.Equal(7, editor.TakeImportJob());
        Assert.Null(editor.TakeImportJob());

        editor.StartImported(Imported());
        Assert.Null(editor.TakeImportJob());
    }

    [Fact]
    public void ImportJob_IsDropped_WhenAnotherDraftStartsOrTheEditorCloses()
    {
        var editor = new RecipeEditor();

        editor.StartImported(Imported(), importJobId: 7);
        editor.StartNew();
        Assert.Null(editor.TakeImportJob());

        editor.StartImported(Imported(), importJobId: 8);
        editor.Close();
        Assert.Null(editor.TakeImportJob());
    }

    [Theory]
    [InlineData(AiImportReason.NotSetUp, "ErrAiNotSetUp")]
    [InlineData(AiImportReason.Paused, "ErrAiPaused")]
    [InlineData(AiImportReason.Busy, "ErrAiBusy")]
    [InlineData(AiImportReason.NoRecipe, "ErrAiNoRecipe")]
    [InlineData(AiImportReason.TimedOut, "ErrAiTimedOut")]
    [InlineData(AiImportReason.Stopped, "ErrAiStopped")]
    [InlineData(AiImportReason.Failed, "ErrAiFailed")]
    [InlineData(null, "ErrAiFailed")]
    public void AiReasonText_PicksTheTextOfTheReason(AiImportReason? reason, string key)
    {
        Assert.Equal(key, AiReasonText.Of(new KeyLocalizer(), reason));
    }

    [Fact]
    public void Summary_OneOfEach_UsesTheSingularTexts()
    {
        var text = ImportText.Summary(new KeyLocalizer(), new ImportReport(1, 1, 1, 0), toCheck: 1);

        Assert.Equal("SummaryStart(IngredientsCountOne, StepsCountOne; ConvertedOne; CheckOne) CheckHint OwnWords", text);
    }

    [Fact]
    public void Summary_SeveralWithACut_UsesCountsAndTheCutNote()
    {
        var text = ImportText.Summary(new KeyLocalizer(), new ImportReport(12, 6, 3, 2), toCheck: 2);

        Assert.Equal("SummaryStart(IngredientsCountMany(12), StepsCountMany(6); ConvertedMany(3); CheckMany(2)) CutNote CheckHint OwnWords", text);
    }

    [Fact]
    public void Summary_NothingToCheckOrConvert_HoldsTheCountsAndTheOwnWordsAdvice()
    {
        var text = ImportText.Summary(new KeyLocalizer(), new ImportReport(2, 3, 0, 0), toCheck: 0);

        Assert.Equal("SummaryStart(IngredientsCountMany(2), StepsCountMany(3)) OwnWords", text);
    }

    [Fact]
    public void UkHint_LineReadAsAUsPint_NamesTheUnitAndTheUkAmount()
    {
        var text = ImportText.UkHint(new KeyLocalizer(), new EnglishWords(), new UkValue(UsUnit.Pint, 570));

        Assert.Equal("LineCheckUk(UsPint, 570 ml)", text);
    }

    [Fact]
    public void UkHint_LineOfTwoUsPints_GivesTheUkAmountOfTheWholeLine()
    {
        var uk = UkUnits.Of(2, UsUnit.Pint)!;

        var text = ImportText.UkHint(new EnglishImportWords(), new EnglishWords(), uk);

        var whole = RecipeText.Amount(new EnglishWords(), uk.Millilitres, Unit.Millilitre);
        Assert.Equal($"Read as a US measure: pint. In the UK measure, that is {whole}.", text);
    }

    [Theory]
    [InlineData("ImportStrings.resx")]
    [InlineData("ImportStrings.nl.resx")]
    public void UkHintTexts_ExistForEveryUnitWithAUkTwin_InBothLanguages(string file)
    {
        var texts = ResourceTexts.Read(file);

        Assert.Contains("{0}", texts["LineCheckUk"], StringComparison.Ordinal);
        Assert.Contains("{1}", texts["LineCheckUk"], StringComparison.Ordinal);
        foreach (var unit in new[] { UsUnit.Pint, UsUnit.Quart, UsUnit.Gallon, UsUnit.FluidOunce })
        {
            Assert.False(string.IsNullOrWhiteSpace(texts[$"Us{unit}"]), unit.ToString());
        }
    }

    [Fact]
    public void StartImported_AfterABannerWasClosed_ShowsTheBannerAgain()
    {
        var editor = new RecipeEditor();
        editor.StartImported(Imported(readyIn: null));
        editor.Draft!.ImportBannerClosed = true;

        editor.StartImported(Imported(readyIn: null));

        Assert.False(editor.Draft!.ImportBannerClosed);
    }

    private static ImportApi ApiAnswering(HttpStatusCode status, string body) =>
        new(new HttpClient(new Answer(status, body)) { BaseAddress = new Uri("https://example.com") }, NullLogger<ImportApi>.Instance, RecipeKit.Status(), RecipeKit.Kept());

    [Fact]
    public async Task Link_BadRequestWithAReason_IsInvalidWithThatReason()
    {
        var body = JsonSerializer.Serialize(new LinkImportAnswer(null, LinkImportReason.NoRecipe), RSipeJsonContext.Default.LinkImportAnswer);

        var result = await ApiAnswering(HttpStatusCode.BadRequest, body).LinkAsync("https://example.com/p");

        Assert.Equal(ApiOutcome.Invalid, result.Outcome);
        Assert.Equal(LinkImportReason.NoRecipe, result.Value!.Reason);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("not json")]
    public async Task Link_BadRequestWithoutAReason_Fails(string body)
    {
        var result = await ApiAnswering(HttpStatusCode.BadRequest, body).LinkAsync("https://example.com/p");

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
    }

    [Fact]
    public async Task Text_BadRequestWithAReason_IsInvalidWithThatReason()
    {
        var body = JsonSerializer.Serialize(new AiImportAnswer(null, AiImportReason.Busy), RSipeJsonContext.Default.AiImportAnswer);

        var reading = await ApiAnswering(HttpStatusCode.BadRequest, body).TextAsync("2 eggs", null);

        Assert.Null(reading.JobId);
        Assert.Equal(ApiOutcome.Invalid, reading.Answer!.Outcome);
        Assert.Equal(AiImportReason.Busy, reading.Answer.Value!.Reason);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("not json")]
    public async Task Text_BadRequestWithoutAReason_Fails(string body)
    {
        var reading = await ApiAnswering(HttpStatusCode.BadRequest, body).TextAsync("2 eggs", null);

        Assert.Null(reading.JobId);
        Assert.Equal(ApiOutcome.Failed, reading.Answer!.Outcome);
    }

    [Fact]
    public async Task Text_AcceptedWithAJobId_StartsTheJob()
    {
        var reading = await ApiAnswering(HttpStatusCode.Accepted, "{\"id\":42}").TextAsync("2 eggs", null);

        Assert.Equal(42, reading.JobId);
        Assert.Null(reading.Answer);
    }

    [Fact]
    public async Task Text_AcceptedWithABrokenBody_Fails()
    {
        var reading = await ApiAnswering(HttpStatusCode.Accepted, "not json").TextAsync("2 eggs", null);

        Assert.Null(reading.JobId);
        Assert.Equal(ApiOutcome.Failed, reading.Answer!.Outcome);
    }

    [Fact]
    public async Task Text_OKWithARecipe_IsTheRecipeOfAServerThatStillReadsDuringTheCall()
    {
        var recipe = new ImportedRecipe("Soup", null, null, null, null, null, [], ["Boil."]);
        var body = JsonSerializer.Serialize(new AiImportAnswer(recipe, null), RSipeJsonContext.Default.AiImportAnswer);

        var reading = await ApiAnswering(HttpStatusCode.OK, body).TextAsync("2 eggs", null);

        Assert.Null(reading.JobId);
        Assert.Equal(ApiOutcome.Ok, reading.Answer!.Outcome);
        Assert.Equal("Soup", reading.Answer.Value!.Recipe!.Name);
    }

    [Fact]
    public async Task Text_TooMany_IsTooMany()
    {
        var reading = await ApiAnswering(HttpStatusCode.TooManyRequests, "").TextAsync("2 eggs", null);

        Assert.Null(reading.JobId);
        Assert.Equal(ApiOutcome.TooMany, reading.Answer!.Outcome);
    }

    [Fact]
    public async Task Text_WithALanguage_SendsTheTextAndTheLanguage()
    {
        string? body = null;
        var http = new HttpClient(new Capture(text => body = text)) { BaseAddress = new Uri("https://example.com") };
        var api = new ImportApi(http, NullLogger<ImportApi>.Instance, RecipeKit.Status(), RecipeKit.Kept());

        var reading = await api.TextAsync("2 eggs", "nl");

        Assert.Equal(1, reading.JobId);
        using var json = JsonDocument.Parse(body!);
        Assert.Equal("2 eggs", json.RootElement.GetProperty("text").GetString());
        Assert.Equal("nl", json.RootElement.GetProperty("language").GetString());
    }

    [Fact]
    public async Task Text_WithoutAConnection_AsksNoServer_AndIsReadOnTheDevice()
    {
        // The stand-in server would answer Ok, so Unavailable says it was not asked.
        var server = new Answer(HttpStatusCode.OK, AiBody(new AiImportAnswer(null, null)));
        var http = new HttpClient(server) { BaseAddress = new Uri("http://localhost") };
        var api = new ImportApi(http, NullLogger<ImportApi>.Instance, new OutboxKit.FakeStatus { Unreachable = true }, RecipeKit.Kept());

        var reading = await api.TextAsync("2 eggs", null);

        Assert.Null(reading.JobId);
        Assert.Equal(ApiOutcome.Unavailable, reading.Answer!.Outcome);
        Assert.Equal(TextImportRouting.Decision.ReadOnDeviceWithNotice, TextImportRouting.Decide(reading.Answer));
    }

    private static string AiBody(AiImportAnswer answer) => JsonSerializer.Serialize(answer, RSipeJsonContext.Default.AiImportAnswer);

    [Fact]
    public void PhotoReply_Bang_IsAPhotoTheBrowserCouldNotRead()
    {
        var reading = ImportApi.ReadPhotoReply("!");

        Assert.Null(reading.JobId);
        Assert.Null(reading.Refused);
    }

    [Theory]
    [InlineData("0\t\t", true)]
    [InlineData("0\t", true)]
    [InlineData("503\t\t", true)]
    [InlineData("503\t", true)]
    [InlineData("502\t", true)]
    [InlineData("504\t\t", true)]
    [InlineData("524\t\t", true)]
    [InlineData("500\t\t", false)]
    [InlineData("200\t{}", false)]
    [InlineData("!", false)]
    [InlineData("", false)]
    public void APhotoSend_WithNoAnswerOrAGatewayError_IsAFailedCall(string reply, bool offline)
    {
        // The browser sends the photos itself, so ApiCall does not see these calls (PUT of a recipe photo, POST of an import).
        Assert.Equal(offline, ApiStatus.MeansOffline(reply));
    }

    [Fact]
    public void PhotoReply_202WithAJobId_StartsTheJob()
    {
        var reading = ImportApi.ReadPhotoReply("202\t\t{\"id\":42}");

        Assert.Equal(42, reading.JobId);
        Assert.Null(reading.Refused);
    }

    [Fact]
    public void PhotoReply_400WithAReason_IsInvalidWithThatReason()
    {
        var reading = ImportApi.ReadPhotoReply("400\t\t" + AiBody(new AiImportAnswer(null, AiImportReason.NotSetUp)));

        Assert.Equal(ApiOutcome.Invalid, reading.Refused!.Outcome);
        Assert.Equal(AiImportReason.NotSetUp, reading.Refused.Value!.Reason);
        Assert.Null(reading.JobId);
    }

    [Fact]
    public void PhotoReply_429_IsTooManyWithTheRetryAfter()
    {
        var reading = ImportApi.ReadPhotoReply("429\t3600\t");

        Assert.Equal(ApiOutcome.TooMany, reading.Refused!.Outcome);
        Assert.Equal(TimeSpan.FromHours(1), reading.Refused.RetryAfter);
    }

    [Theory]
    [InlineData("0\t\t")]
    [InlineData("504\t\t")]
    [InlineData("200\t\t{\"id\":1}")]
    [InlineData("202\t\tnot json")]
    [InlineData("400\t\t{}")]
    [InlineData("garbage")]
    [InlineData("x\t\t")]
    public void PhotoReply_AnythingElse_Fails(string reply)
    {
        var reading = ImportApi.ReadPhotoReply(reply);

        Assert.Null(reading.JobId);
        Assert.Equal(ApiOutcome.Failed, reading.Refused!.Outcome);
    }

    [Fact]
    public void AddedPhotos_Ok_ListsTheHandleAndPreviewOfEachKeptPhoto()
    {
        var (over, added) = ImportApi.ReadAddedPhotos("ok\n1\tblob:fake/1\n2\tblob:fake/2");

        Assert.False(over);
        Assert.Equal([("1", "blob:fake/1"), ("2", "blob:fake/2")], added);
    }

    [Fact]
    public void AddedPhotos_Over_SaysSoAndKeepsTheFirstPhotos()
    {
        var (over, added) = ImportApi.ReadAddedPhotos("over\n1\tblob:fake/1");

        Assert.True(over);
        Assert.Equal([("1", "blob:fake/1")], added);
    }

    [Fact]
    public void AddedPhotos_WithoutLines_HasNoPhoto()
    {
        var (over, added) = ImportApi.ReadAddedPhotos("ok");

        Assert.False(over);
        Assert.Empty(added);
    }

    // A stand-in server: every call gets the same status and JSON body.
    private sealed class Answer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }

    // A stand-in server that keeps the body of the request and answers 202 with a job id.
    private sealed class Capture(Action<string> keep) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            keep(await request.Content!.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent("{\"id\":1}", Encoding.UTF8, "application/json") };
        }
    }

    private static ApiResult<AiImportAnswer> AiAnswer(ApiOutcome outcome, AiImportReason? reason = null, ImportedRecipe? recipe = null) =>
        new(outcome, new AiImportAnswer(recipe, reason), []);

    [Fact]
    public void Decide_AnAiRecipe_UsesIt()
    {
        var recipe = new ImportedRecipe("Soup", null, null, null, null, null, [], ["Boil."]);

        Assert.Equal(TextImportRouting.Decision.UseAiRecipe, TextImportRouting.Decide(AiAnswer(ApiOutcome.Ok, recipe: recipe)));
    }

    [Theory]
    [InlineData(AiImportReason.Paused)]
    [InlineData(AiImportReason.Busy)]
    [InlineData(AiImportReason.Failed)]
    public void Decide_TheAiWasNotAvailable_ReadsOnDeviceWithANotice(AiImportReason reason)
    {
        Assert.Equal(TextImportRouting.Decision.ReadOnDeviceWithNotice, TextImportRouting.Decide(AiAnswer(ApiOutcome.Invalid, reason)));
    }

    [Fact]
    public void Decide_OverTheDailyLimit_ReadsOnDeviceWithANotice()
    {
        Assert.Equal(TextImportRouting.Decision.ReadOnDeviceWithNotice, TextImportRouting.Decide(AiAnswer(ApiOutcome.TooMany)));
    }

    [Fact]
    public void Decide_AnAnswerThatDidNotArrive_ReadsOnDeviceWithANotice()
    {
        Assert.Equal(TextImportRouting.Decision.ReadOnDeviceWithNotice, TextImportRouting.Decide(AiAnswer(ApiOutcome.Failed)));
    }

    [Fact]
    public void Decide_NoAiSetUp_ReadsOnDeviceWithoutANotice()
    {
        Assert.Equal(TextImportRouting.Decision.ReadOnDevice, TextImportRouting.Decide(AiAnswer(ApiOutcome.Invalid, AiImportReason.NotSetUp)));
    }

    [Fact]
    public void Decide_NoRecipe_IsAnError()
    {
        Assert.Equal(TextImportRouting.Decision.NoRecipe, TextImportRouting.Decide(AiAnswer(ApiOutcome.Invalid, AiImportReason.NoRecipe)));
    }

    [Theory]
    [InlineData(AiImportReason.NotSetUp, false)]
    [InlineData(AiImportReason.Paused, true)]
    [InlineData(AiImportReason.Busy, true)]
    [InlineData(AiImportReason.Failed, true)]
    [InlineData(AiImportReason.NoRecipe, true)]
    [InlineData(AiImportReason.TimedOut, true)]
    [InlineData(AiImportReason.Stopped, true)]
    public void SaysAiNotAvailable_NotSetUpIsTheOnlyReasonWithoutANotice(AiImportReason reason, bool expected)
    {
        Assert.Equal(expected, TextImportRouting.SaysAiNotAvailable(reason));
    }

    [Fact]
    public void Summary_AiNotAvailable_AddsTheNotice()
    {
        var text = ImportText.Summary(new KeyLocalizer(), new ImportReport(2, 3, 0, 0, AiNotAvailable: true), toCheck: 0);

        Assert.Equal("SummaryStart(IngredientsCountMany(2), StepsCountMany(3)) AiNotAvailableNote OwnWords", text);
    }

    /// <summary>Gives the English texts of ImportStrings.resx.</summary>
    private sealed class EnglishImportWords : IStringLocalizer<ImportStrings>
    {
        private static readonly Dictionary<string, string> Texts = ResourceTexts.Read("ImportStrings.resx");

        public LocalizedString this[string name] => new(name, Texts[name]);

        public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(CultureInfo.InvariantCulture, Texts[name], arguments));

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }

    /// <summary>Gives each text as its key and arguments, so a test sees which text was picked.</summary>
    private sealed class KeyLocalizer : IStringLocalizer<ImportStrings>
    {
        public LocalizedString this[string name] => new(name, name);

        public LocalizedString this[string name, params object[] arguments] =>
            new(name, $"{name}({string.Join(", ", arguments)})");

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
