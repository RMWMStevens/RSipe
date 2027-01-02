using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;
using RSipe.Providers.Mistral;

namespace RSipe.App.Tests;

// The Mistral recipe reader with a fake HTTP handler: the request it builds for a photo and for text, the answer it reads, and how it fails.
public sealed class MistralRecipeReaderTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly byte[] Photo = [0xFF, 0xD8, 1, 2, 3, 0xFF, 0xD9];

    private const string Recipe = """
        {"name":"Bladerdeegtaart","description":null,"yield":4,"minutes":null,"language":"nl",
         "ingredients":[{"heading":null,"line":"400 gr broccoli"},{"heading":"Saus","line":"2 eieren"},{"heading":null,"line":"  "}],
         "steps":["Snijd de broccoli.","Bak de taart af.",""]}
        """;

    private static string Answer(string content, int input = 2100, int output = 410) => JsonSerializer.Serialize(new
    {
        id = "x",
        choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant", content } } },
        usage = new { prompt_tokens = input, completion_tokens = output, total_tokens = input + output },
    });

    private static MistralRecipeReader Reader(Func<HttpRequestMessage, HttpResponseMessage> answer, MistralOptions? options = null) =>
        new(new HttpClient(new StubHandler(answer)), Options.Create(options ?? new MistralOptions { ApiKey = "test-key" }));

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    [Fact]
    public async Task ReadPhoto_SendsOneCallWithTheImageAsADataUrl_AndAStrictSchema_AndNoTemperature()
    {
        HttpRequestMessage? sent = null;
        string? body = null;
        var reader = Reader(request =>
        {
            sent = request;
            body = request.Content!.ReadAsStringAsync(Token).Result;
            return Json(Answer(Recipe));
        });

        await reader.ReadPhotosAsync([Photo], [], Token);

        Assert.Equal("https://api.eu.mistral.ai/v1/chat/completions", sent!.RequestUri!.ToString());
        Assert.Equal("test-key", sent.Headers.Authorization!.Parameter);
        using var document = JsonDocument.Parse(body!);
        var root = document.RootElement;
        Assert.Equal("mistral-5-flash", root.GetProperty("model").GetString());
        Assert.Equal(32_000, root.GetProperty("max_tokens").GetInt32());
        var format = root.GetProperty("response_format");
        Assert.Equal("json_schema", format.GetProperty("type").GetString());
        Assert.True(format.GetProperty("json_schema").GetProperty("strict").GetBoolean());
        Assert.False(root.TryGetProperty("temperature", out _));
        Assert.Equal("low", root.GetProperty("reasoning_effort").GetString());
        var user = root.GetProperty("messages")[1];
        Assert.Equal("user", user.GetProperty("role").GetString());
        var image = user.GetProperty("content")[1];
        Assert.Equal("image_url", image.GetProperty("type").GetString());
        Assert.Equal("data:image/jpeg;base64," + Convert.ToBase64String(Photo), image.GetProperty("image_url").GetString());
        var prompt = root.GetProperty("messages")[0].GetProperty("content").GetString()!;
        Assert.Contains("turned or sideways", prompt, StringComparison.Ordinal);
        Assert.Contains("hard to read, write ... in its place", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("leave it out", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadPhotos_ThreePhotos_GoInOneCallAsThreeImagesInPageOrder()
    {
        string? body = null;
        var reader = Reader(request =>
        {
            body = request.Content!.ReadAsStringAsync(Token).Result;
            return Json(Answer(Recipe));
        });
        byte[] second = [0xFF, 0xD8, 9, 0xFF, 0xD9];
        byte[] third = [0xFF, 0xD8, 8, 7, 0xFF, 0xD9];

        await reader.ReadPhotosAsync([Photo, second, third], [], Token);

        using var document = JsonDocument.Parse(body!);
        var content = document.RootElement.GetProperty("messages")[1].GetProperty("content");
        Assert.Equal(4, content.GetArrayLength());
        Assert.Equal("text", content[0].GetProperty("type").GetString());
        byte[][] pages = [Photo, second, third];
        for (var page = 0; page < pages.Length; page++)
        {
            Assert.Equal("image_url", content[page + 1].GetProperty("type").GetString());
            Assert.Equal("data:image/jpeg;base64," + Convert.ToBase64String(pages[page]), content[page + 1].GetProperty("image_url").GetString());
        }

        Assert.Contains("ONE recipe", document.RootElement.GetProperty("messages")[0].GetProperty("content").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadText_SendsTheTextAsTheUserMessage_AndTheEffortComesFromTheSetting()
    {
        string? body = null;
        var reader = Reader(
            request =>
            {
                body = request.Content!.ReadAsStringAsync(Token).Result;
                return Json(Answer(Recipe));
            },
            new MistralOptions { ApiKey = "k", ImportReasoningEffort = " " });

        await reader.ReadTextAsync("Soup\n2 eggs", [], Token);

        using var document = JsonDocument.Parse(body!);
        var root = document.RootElement;
        Assert.Equal("Soup\n2 eggs", root.GetProperty("messages")[1].GetProperty("content").GetString());
        Assert.False(root.TryGetProperty("reasoning_effort", out _));
        var prompt = root.GetProperty("messages")[0].GetProperty("content").GetString()!;
        Assert.Contains("hard to read, write ... in its place", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("no headings", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("leave it out", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadText_SendsOnlyTheCataloguesDutchAndEnglishNames_AndAsksForTheSecondLine()
    {
        string? body = null;
        var reader = Reader(request =>
        {
            body = request.Content!.ReadAsStringAsync(Token).Result;
            return Json(Answer(Recipe));
        });
        IngredientName[] catalogue = [new(7, "roomboter", "PLURAL_NL", "butter", "PLURAL_EN", ShortNames: "SHORT_NAME")];

        await reader.ReadTextAsync("50 g koude boter", catalogue, Token);

        using var document = JsonDocument.Parse(body!);
        var root = document.RootElement;
        var prompt = root.GetProperty("messages")[0].GetProperty("content").GetString()!;
        Assert.Contains("roomboter / butter", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("PLURAL_NL", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("PLURAL_EN", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("SHORT_NAME", prompt, StringComparison.Ordinal);
        Assert.Contains("amount after the name", prompt, StringComparison.Ordinal);
        Assert.Contains("use the name in the recipe's language in suggestedText and in the steps", prompt, StringComparison.Ordinal);
        Assert.Contains("\"red onion half\" can become \"1/2 red onion\"", prompt, StringComparison.Ordinal);
        Assert.Contains("\"lime juice 2 tbsp\" can become \"2 tbsp lime juice\"", prompt, StringComparison.Ordinal);
        Assert.Contains("\"coriander handful\" can become \"1 coriander, handful\"", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("1/2 rode ui", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("2 tbsp limoensap", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("1 koriander, handful", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("also for an English recipe", prompt, StringComparison.Ordinal);
        Assert.Contains("self-raising flour", prompt, StringComparison.Ordinal);
        Assert.Contains("de saus", prompt, StringComparison.Ordinal);
        Assert.Contains("geitenboter is not roomboter", prompt, StringComparison.Ordinal);
        var item = root.GetProperty("response_format").GetProperty("json_schema").GetProperty("schema")
            .GetProperty("properties").GetProperty("ingredients").GetProperty("items");
        Assert.Contains(item.GetProperty("required").EnumerateArray(), value => value.GetString() == "suggestedText");
        Assert.Equal(JsonValueKind.Array, item.GetProperty("properties").GetProperty("suggestedText").GetProperty("type").ValueKind);
    }

    [Fact]
    public async Task Read_MapsSuggestedText_AndTreatsNullBlankAndMissingAsNoSuggestion()
    {
        const string Content = """
            {"name":"Toast","description":null,"yield":null,"minutes":null,"language":"nl","ingredients":[
              {"heading":null,"line":"50 g koude boter","suggestedText":"50 g roomboter, koud"},
              {"heading":null,"line":"2 eieren","suggestedText":null},
              {"heading":null,"line":"3 el suiker","suggestedText":" "},
              {"heading":null,"line":"200 g bloem"}],
             "steps":["Bak."]}
            """;

        var recipe = (await Reader(_ => Json(Answer(Content))).ReadTextAsync("x", [], Token)).Recipe;

        Assert.Equal(
            ["50 g roomboter, koud", null, null, null],
            recipe.Ingredients.Select(line => line.SuggestedText));
        Assert.Equal("50 g koude boter", recipe.Ingredients[0].Text);
    }

    [Fact]
    public async Task Read_MapsTheAnswerToAnImportedRecipe_AndLeavesBlankLinesAndStepsOut()
    {
        var result = await Reader(_ => Json(Answer(Recipe))).ReadPhotosAsync([Photo], [], Token);

        Assert.Equal(2100, result.InputTokens);
        Assert.Equal(410, result.OutputTokens);
        var recipe = result.Recipe;
        Assert.Equal("Bladerdeegtaart", recipe.Name);
        Assert.Null(recipe.Description);
        Assert.Equal(4, recipe.YieldAmount);
        Assert.Null(recipe.ReadyInMinutes);
        Assert.Equal("nl", recipe.Language);
        Assert.Equal([("400 gr broccoli", null), ("2 eieren", "Saus")], recipe.Ingredients.Select(line => (line.Text, line.Section)));
        Assert.Equal(["Snijd de broccoli.", "Bak de taart af."], recipe.Steps);
    }

    [Fact]
    public async Task Read_ContentAsAListOfChunks_JoinsTheTextAndSkipsTheThinking()
    {
        // Flash answers content as [thinking, text]; the thinking is never read.
        var chunks = JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new
                {
                    message = new
                    {
                        content = new object[]
                        {
                            new { type = "thinking", thinking = new[] { new { type = "text", text = "I think the page is turned. {not json" } } },
                            new { type = "text", text = Recipe },
                        },
                    },
                },
            },
            usage = new { prompt_tokens = 10, completion_tokens = 20 },
        });

        var result = await Reader(_ => Json(chunks)).ReadPhotosAsync([Photo], [], Token);

        Assert.Equal("Bladerdeegtaart", result.Recipe.Name);
        Assert.Equal(20, result.OutputTokens);
    }

    [Fact]
    public async Task Read_AnUnknownLanguageOrABadNumber_BecomesNull()
    {
        const string Odd = """{"name":"x","description":"d","yield":0,"minutes":"soon","language":"de","ingredients":[],"steps":[]}""";

        var recipe = (await Reader(_ => Json(Answer(Odd))).ReadTextAsync("x", [], Token)).Recipe;

        Assert.Null(recipe.Language);
        Assert.Null(recipe.YieldAmount);
        Assert.Null(recipe.ReadyInMinutes);
        Assert.Equal("d", recipe.Description);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("""{"name":"x"}""")]
    [InlineData("""{"name":"x","ingredients":"two eggs","steps":[]}""")]
    [InlineData("""{"name":"x","ingredients":[{"heading":null}],"steps":[]}""")]
    [InlineData("[]")]
    public async Task Read_AnAnswerThatIsNotTheShape_IsABadAnswer(string content)
    {
        var exception = await Assert.ThrowsAsync<RecipeReadException>(() => Reader(_ => Json(Answer(content))).ReadPhotosAsync([Photo], [], Token));

        Assert.Equal(RecipeReadFailure.BadAnswer, exception.Failure);
    }

    [Fact]
    public async Task Read_AnAnswerCutOffAtMaxTokens_IsABadAnswerThatSaysSo()
    {
        var body = JsonSerializer.Serialize(new
        {
            choices = new[] { new { finish_reason = "length", message = new { content = """{"name":"Blader""" } } },
            usage = new { prompt_tokens = 1, completion_tokens = 1 },
        });

        var exception = await Assert.ThrowsAsync<RecipeReadException>(() => Reader(_ => Json(body)).ReadTextAsync("x", [], Token));

        Assert.Equal(RecipeReadFailure.BadAnswer, exception.Failure);
        Assert.Contains("cut off at max_tokens", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Read_AnAnswerWithNoContent_IsABadAnswer()
    {
        var empty = JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = new object[0] } } }, usage = new { prompt_tokens = 1, completion_tokens = 1 } });

        var exception = await Assert.ThrowsAsync<RecipeReadException>(() => Reader(_ => Json(empty)).ReadPhotosAsync([Photo], [], Token));

        Assert.Equal(RecipeReadFailure.BadAnswer, exception.Failure);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, RecipeReadFailure.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, RecipeReadFailure.Unauthorized)]
    [InlineData(HttpStatusCode.PaymentRequired, RecipeReadFailure.CreditUsedUp)]
    [InlineData(HttpStatusCode.TooManyRequests, RecipeReadFailure.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, RecipeReadFailure.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, RecipeReadFailure.Unavailable)]
    public async Task Read_MapsTheStatusToAFailure_AndTheMessageHoldsNeitherThePhotoNorTheAnswer(HttpStatusCode status, RecipeReadFailure failure)
    {
        var reader = Reader(_ => Json("""{"message":"secret body text"}""", status));

        var exception = await Assert.ThrowsAsync<RecipeReadException>(() => reader.ReadPhotosAsync([Photo], [], Token));

        Assert.Equal(failure, exception.Failure);
        Assert.DoesNotContain("secret", exception.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Convert.ToBase64String(Photo), exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Read_WhenTheCallTimesOut_IsTimedOut_ForTextAndForPhotos()
    {
        var reader = new MistralRecipeReader(
            new HttpClient(new HangingHandler()), Options.Create(new MistralOptions { ApiKey = "k", ImportTimeoutSeconds = 1 }));

        var text = await Assert.ThrowsAsync<RecipeReadException>(() => reader.ReadTextAsync("x", [], Token));
        var photos = await Assert.ThrowsAsync<RecipeReadException>(() => reader.ReadPhotosAsync([Photo], [], Token));

        Assert.Equal(RecipeReadFailure.TimedOut, text.Failure);
        Assert.Equal(RecipeReadFailure.TimedOut, photos.Failure);
    }

    [Fact]
    public async Task Read_WhenTheCallerCancels_IsNotATimeOut()
    {
        var reader = new MistralRecipeReader(new HttpClient(new HangingHandler()), Options.Create(new MistralOptions { ApiKey = "k" }));
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);
        cancel.CancelAfter(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.ReadPhotosAsync([Photo], [], cancel.Token));
    }

    [Fact]
    public void ImportSettings_DefaultToLowEffortAndOneHundredTwentySecondsForTextAndPhotos()
    {
        var options = new MistralOptions();

        Assert.Equal("low", options.ImportReasoningEffort);
        Assert.Equal(120, options.ImportTimeoutSeconds);
    }

    [Fact]
    public void AddMistral_WithAKey_RegistersTheReader_AndWithoutOneRegistersNothing()
    {
        IServiceProvider Build(string? key, out bool registered)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Mistral:ApiKey"] = key }).Build();
            var services = new ServiceCollection();
            registered = services.AddMistral(configuration);
            return services.BuildServiceProvider();
        }

        Assert.Null(Build(null, out var off).GetService<IRecipeReader>());
        Assert.False(off);
        Assert.IsType<MistralRecipeReader>(Build("key", out var on).GetService<IRecipeReader>());
        Assert.True(on);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }

    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage();
        }
    }
}
