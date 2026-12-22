using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RSipe.Lib.Import;
using RSipe.Lib.Translation;
using RSipe.Providers.Mistral;

namespace RSipe.App.Tests;

// The Mistral client with a fake HTTP handler: the request it builds, the answer it reads, and how it fails.
public sealed class MistralTranslatorTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static TranslationRequest Request() => new(
        TextLanguage.English,
        new Dictionary<string, string> { ["name"] = "Chicken satay", ["step:0"] = "Mix the chicken thigh." },
        [new GlossaryEntry("kippendij", "chicken thigh")],
        [new NameToTranslate("ing:9", "dragon fruit", TextLanguage.English)]);

    private static string Answer(string content, int input = 321, int output = 123) => JsonSerializer.Serialize(new
    {
        id = "x",
        choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant", content } } },
        usage = new { prompt_tokens = input, completion_tokens = output, total_tokens = input + output },
    });

    private static MistralTranslator Translator(Func<HttpRequestMessage, HttpResponseMessage> answer, MistralOptions? options = null) =>
        new(new HttpClient(new StubHandler(answer)), Options.Create(options ?? new MistralOptions { ApiKey = "test-key" }));

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Translate_SendsOneJsonCallToTheEuEndpointWithTheKey()
    {
        HttpRequestMessage? sent = null;
        string? body = null;
        var translator = Translator(request =>
        {
            sent = request;
            body = request.Content!.ReadAsStringAsync(Token).Result;
            return Json(Answer("""{"texts":{"name":"Kipsaté"},"names":{}}"""));
        });

        await translator.TranslateAsync(Request(), Token);

        Assert.Equal(HttpMethod.Post, sent!.Method);
        Assert.Equal("https://api.eu.mistral.ai/v1/chat/completions", sent.RequestUri!.ToString());
        Assert.Equal("Bearer", sent.Headers.Authorization!.Scheme);
        Assert.Equal("test-key", sent.Headers.Authorization.Parameter);
        using var document = JsonDocument.Parse(body!);
        var root = document.RootElement;
        Assert.Equal("mistral-5-flash", root.GetProperty("model").GetString());
        Assert.Equal(32_000, root.GetProperty("max_tokens").GetInt32());
        Assert.Equal("json_object", root.GetProperty("response_format").GetProperty("type").GetString());
        // Flash answers HTTP 400 to a temperature of 0, and no effort is set by default.
        Assert.False(root.TryGetProperty("temperature", out _));
        Assert.False(root.TryGetProperty("reasoning_effort", out _));
        var messages = root.GetProperty("messages");
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        using var input = JsonDocument.Parse(messages[1].GetProperty("content").GetString()!);
        Assert.Equal("en", input.RootElement.GetProperty("from").GetString());
        Assert.Equal("Chicken satay", input.RootElement.GetProperty("texts").GetProperty("name").GetString());
        Assert.Equal("chicken thigh", input.RootElement.GetProperty("glossary")[0].GetProperty("en").GetString());
        Assert.Equal("en", input.RootElement.GetProperty("names").GetProperty("ing:9").GetProperty("from").GetString());
        // The key is a header only.
        Assert.DoesNotContain("test-key", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("length")]
    [InlineData("model_length")]
    public async Task Translate_AnAnswerCutOffAtMaxTokens_IsABadAnswerThatSaysSo(string finishReason)
    {
        var body = JsonSerializer.Serialize(new
        {
            choices = new[] { new { finish_reason = finishReason, message = new { content = """{"texts":{"name":"Kips""" } } },
            usage = new { prompt_tokens = 1, completion_tokens = 1 },
        });

        var exception = await Assert.ThrowsAsync<TranslationException>(() => Translator(_ => Json(body)).TranslateAsync(Request(), Token));

        Assert.Equal(TranslationFailure.BadAnswer, exception.Failure);
        Assert.Contains("cut off at max_tokens", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Translate_WithAReasoningEffortSetting_SendsIt()
    {
        string? body = null;
        var translator = Translator(
            request =>
            {
                body = request.Content!.ReadAsStringAsync(Token).Result;
                return Json(Answer("""{"texts":{},"names":{}}"""));
            },
            new MistralOptions { ApiKey = "test-key", Model = "other-model", TranslationReasoningEffort = "low" });

        await translator.TranslateAsync(Request(), Token);

        using var document = JsonDocument.Parse(body!);
        Assert.Equal("low", document.RootElement.GetProperty("reasoning_effort").GetString());
        Assert.Equal("other-model", document.RootElement.GetProperty("model").GetString());
    }

    [Fact]
    public async Task Translate_ContentAsAListOfChunks_JoinsTheTextAndSkipsTheThinking()
    {
        // The shape Flash answers with: a "thinking" chunk, then the "text" chunk (synthetic words).
        var chunks = new object[]
        {
            new { type = "thinking", thinking = new[] { new { type = "text", text = "The glossary has no entry, so I keep going." } } },
            new { type = "text", text = "{\"texts\":{\"name\":\"Kipsaté\"," },
            new { type = "text", text = "\"step:0\":\"Meng de kippendij.\"},\"names\":{\"ing:9\":\"drakenfruit\"}}" },
        };
        var body = JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { role = "assistant", content = chunks } } },
            usage = new { prompt_tokens = 10, completion_tokens = 20 },
        });
        var translator = Translator(_ => Json(body));

        var result = await translator.TranslateAsync(Request(), Token);

        Assert.Equal("Kipsaté", result.Texts["name"]);
        Assert.Equal("Meng de kippendij.", result.Texts["step:0"]);
        Assert.Equal("drakenfruit", result.Names["ing:9"]);
        Assert.Equal(new TranslationUsage(10, 20), result.Usage);
    }

    [Theory]
    [InlineData("""[{"type":"thinking","thinking":[{"type":"text","text":"hmm"}]}]""")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("42")]
    public async Task Translate_ContentWithNoTextChunk_IsABadAnswer(string content)
    {
        var body = """{"choices":[{"message":{"role":"assistant","content":""" + content + """}}],"usage":{"prompt_tokens":1,"completion_tokens":1}}""";
        var translator = Translator(_ => Json(body));

        var exception = await Assert.ThrowsAsync<TranslationException>(() => translator.TranslateAsync(Request(), Token));

        Assert.Equal(TranslationFailure.BadAnswer, exception.Failure);
    }

    [Fact]
    public async Task Translate_ReadsTextsNamesAndTokens()
    {
        var translator = Translator(_ => Json(Answer(
            """{"texts":{"name":"Kipsaté","step:0":"Meng de kippendij."},"names":{"ing:9":"drakenfruit"}}""")));

        var result = await translator.TranslateAsync(Request(), Token);

        Assert.Equal("Kipsaté", result.Texts["name"]);
        Assert.Equal("Meng de kippendij.", result.Texts["step:0"]);
        Assert.Equal("drakenfruit", result.Names["ing:9"]);
        Assert.Equal(new TranslationUsage(321, 123), result.Usage);
    }

    [Fact]
    public async Task Translate_IgnoresKeysThatWereNotAsked_AndTextsThatAreBlankOrTooLong()
    {
        var tooLong = new string('x', MistralTranslator.TextMax + 1);
        var translator = Translator(_ => Json(Answer(
            $$$"""{"texts":{"name":"Kipsaté","other":"x","step:0":"  "},"names":{"ing:9":"{{{tooLong}}}","ing:1":"y"}}""")));

        var result = await translator.TranslateAsync(Request(), Token);

        Assert.Equal(["name"], result.Texts.Keys);
        Assert.Empty(result.Names);
    }

    [Fact]
    public async Task Translate_DropsControlCharactersButKeepsLineBreaks()
    {
        var translator = Translator(_ => Json(Answer("""{"texts":{"name":"A\u0007b\nc"},"names":{}}""")));

        var result = await translator.TranslateAsync(Request(), Token);

        Assert.Equal("Ab\nc", result.Texts["name"]);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, TranslationFailure.Unauthorized)]
    [InlineData(HttpStatusCode.PaymentRequired, TranslationFailure.CreditUsedUp)]
    [InlineData(HttpStatusCode.TooManyRequests, TranslationFailure.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, TranslationFailure.Unavailable)]
    public async Task Translate_ABadStatus_FailsWithItsKind(HttpStatusCode status, TranslationFailure expected)
    {
        var translator = Translator(_ => Json("""{"object":"error","message":"nope"}""", status));

        var exception = await Assert.ThrowsAsync<TranslationException>(() => translator.TranslateAsync(Request(), Token));

        Assert.Equal(expected, exception.Failure);
        Assert.DoesNotContain("test-key", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"choices":[]}""")]
    public async Task Translate_AnAnswerThatIsNotTheJsonAskedFor_IsABadAnswer(string body)
    {
        var translator = Translator(_ => Json(body));

        var exception = await Assert.ThrowsAsync<TranslationException>(() => translator.TranslateAsync(Request(), Token));

        Assert.Equal(TranslationFailure.BadAnswer, exception.Failure);
    }

    [Fact]
    public async Task Translate_MessageContentThatIsNotJson_IsABadAnswer()
    {
        var translator = Translator(_ => Json(Answer("Sorry, I cannot do that.")));

        var exception = await Assert.ThrowsAsync<TranslationException>(() => translator.TranslateAsync(Request(), Token));

        Assert.Equal(TranslationFailure.BadAnswer, exception.Failure);
    }

    [Fact]
    public async Task Translate_ANetworkError_IsUnavailable()
    {
        var translator = Translator(_ => throw new HttpRequestException("no route"));

        var exception = await Assert.ThrowsAsync<TranslationException>(() => translator.TranslateAsync(Request(), Token));

        Assert.Equal(TranslationFailure.Unavailable, exception.Failure);
    }

    [Fact]
    public void AddMistral_RegistersTheTranslatorOnlyWithAKey()
    {
        static ServiceProvider Build(string name, string? key, bool registered)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { [name] = key })
                .Build();
            var services = new ServiceCollection();
            Assert.Equal(registered, services.AddMistral(configuration));
            return services.BuildServiceProvider();
        }

        Assert.Null(Build("Mistral:ApiKey", null, registered: false).GetService<ITranslator>());
        Assert.Null(Build("Mistral:ApiKey", " ", registered: false).GetService<ITranslator>());
        // The key of the old section name turns nothing on.
        Assert.Null(Build("Translation:ApiKey", "key", registered: false).GetService<ITranslator>());
        Assert.IsType<MistralTranslator>(Build("Mistral:ApiKey", "key", registered: true).GetService<ITranslator>());
    }

    // A Mistral:TimeoutSeconds above HttpClient's default 100 s must not be cut at 100 s.
    [Fact]
    public void AddMistral_TheClients_HaveNoTimeOutOfTheirOwn()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Mistral:ApiKey"] = "key" })
            .Build();
        var services = new ServiceCollection();
        services.AddMistral(configuration);
        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();

        Assert.Equal(Timeout.InfiniteTimeSpan, factory.CreateClient(nameof(ITranslator)).Timeout);
        Assert.Equal(Timeout.InfiniteTimeSpan, factory.CreateClient(nameof(IRecipeReader)).Timeout);
    }

    [Fact]
    public void BuildBody_ThePrompt_HasTheUnitRuleAndTheGlossaryLine()
    {
        var body = MistralTranslator.BuildBody(new MistralOptions { ApiKey = "test-key" }, Request());
        using var document = JsonDocument.Parse(body.ToJsonString());
        var system = document.RootElement.GetProperty("messages")[0].GetProperty("content").GetString()!;
        Assert.Contains("el = tbsp, tl = tsp, kopje = cup", system, StringComparison.Ordinal);
        Assert.Contains("never convert to another unit", system, StringComparison.Ordinal);
        Assert.Contains("1 pond = 500 g and 1 ons = 100 g", system, StringComparison.Ordinal);
        Assert.Contains("an ounce is oz", system, StringComparison.Ordinal);
        Assert.Contains("half-and-half", system, StringComparison.Ordinal);
        Assert.Contains("maïsgrits", system, StringComparison.Ordinal);
        Assert.Contains("gietijzeren braadpan", system, StringComparison.Ordinal);
        Assert.Contains("kraagkool", system, StringComparison.Ordinal);
        Assert.Contains("raisins in brandy", system, StringComparison.Ordinal);
        Assert.Contains("marrowfat peas", system, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildBody_AFixCall_SendsOnlyTheFlaggedTextsWithTheirPreviousAnswerAndFlags()
    {
        var request = new TranslationRequest(
            TextLanguage.English,
            new Dictionary<string, string> { ["step:0"] = "Mix the chicken." },
            [new GlossaryEntry("kip", "chicken")],
            [],
            new Dictionary<string, string> { ["step:0"] = "Meng de chicken." },
            new Dictionary<string, IReadOnlyList<string>> { ["step:0"] = new List<string> { "chicken" } });
        var body = MistralTranslator.BuildBody(new MistralOptions { ApiKey = "test-key" }, request);
        using var document = JsonDocument.Parse(body.ToJsonString());
        var messages = document.RootElement.GetProperty("messages");
        var system = messages[0].GetProperty("content").GetString()!;
        Assert.Contains("\"previous\"", system, StringComparison.Ordinal);
        Assert.Contains("\"flagged\"", system, StringComparison.Ordinal);
        using var input = JsonDocument.Parse(messages[1].GetProperty("content").GetString()!);
        Assert.Equal("Mix the chicken.", input.RootElement.GetProperty("texts").GetProperty("step:0").GetString());
        Assert.Equal("Meng de chicken.", input.RootElement.GetProperty("previous").GetProperty("step:0").GetString());
        Assert.Equal("chicken", input.RootElement.GetProperty("flagged").GetProperty("step:0")[0].GetString());
        Assert.Empty(input.RootElement.GetProperty("names").EnumerateObject());
    }

    [Fact]
    public void BuildBody_ANormalCall_HasNoPreviousAndNoFlagged()
    {
        var body = MistralTranslator.BuildBody(new MistralOptions { ApiKey = "test-key" }, Request());
        using var document = JsonDocument.Parse(body.ToJsonString());
        var messages = document.RootElement.GetProperty("messages");
        Assert.DoesNotContain("\"previous\"", messages[0].GetProperty("content").GetString()!, StringComparison.Ordinal);
        using var input = JsonDocument.Parse(messages[1].GetProperty("content").GetString()!);
        Assert.False(input.RootElement.TryGetProperty("previous", out _));
        Assert.False(input.RootElement.TryGetProperty("flagged", out _));
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }
}
