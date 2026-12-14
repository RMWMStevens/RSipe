using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RSipe.Lib.Translation;
using RSipe.Providers.Translation;

namespace RSipe.App.Tests;

// The Mistral client with a fake HTTP handler: the request it builds, the answer it reads, and how it fails.
public sealed class MistralTranslatorTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static TranslationRequest Request() => new(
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
            return Json(Answer("""{"language":"en","texts":{"name":"Kipsaté"},"names":{}}"""));
        });

        await translator.TranslateAsync(Request(), Token);

        Assert.Equal(HttpMethod.Post, sent!.Method);
        Assert.Equal("https://api.eu.mistral.ai/v1/chat/completions", sent.RequestUri!.ToString());
        Assert.Equal("Bearer", sent.Headers.Authorization!.Scheme);
        Assert.Equal("test-key", sent.Headers.Authorization.Parameter);
        using var document = JsonDocument.Parse(body!);
        var root = document.RootElement;
        Assert.Equal("mistral-small-2603", root.GetProperty("model").GetString());
        Assert.Equal("json_object", root.GetProperty("response_format").GetProperty("type").GetString());
        var messages = root.GetProperty("messages");
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        using var input = JsonDocument.Parse(messages[1].GetProperty("content").GetString()!);
        Assert.Equal("Chicken satay", input.RootElement.GetProperty("texts").GetProperty("name").GetString());
        Assert.Equal("chicken thigh", input.RootElement.GetProperty("glossary")[0].GetProperty("en").GetString());
        Assert.Equal("en", input.RootElement.GetProperty("names").GetProperty("ing:9").GetProperty("from").GetString());
        // The key is a header only.
        Assert.DoesNotContain("test-key", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Translate_ReadsLanguageTextsNamesAndTokens()
    {
        var translator = Translator(_ => Json(Answer(
            """{"language":"en","texts":{"name":"Kipsaté","step:0":"Meng de kippendij."},"names":{"ing:9":"drakenfruit"}}""")));

        var result = await translator.TranslateAsync(Request(), Token);

        Assert.Equal(TextLanguage.English, result.Language);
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
            $$$"""{"language":"en","texts":{"name":"Kipsaté","other":"x","step:0":"  "},"names":{"ing:9":"{{{tooLong}}}","ing:1":"y"}}""")));

        var result = await translator.TranslateAsync(Request(), Token);

        Assert.Equal(["name"], result.Texts.Keys);
        Assert.Empty(result.Names);
    }

    [Fact]
    public async Task Translate_DropsControlCharactersButKeepsLineBreaks()
    {
        var translator = Translator(_ => Json(Answer("""{"language":"nl","texts":{"name":"A\u0007b\nc"},"names":{}}""")));

        var result = await translator.TranslateAsync(Request(), Token);

        Assert.Equal("Ab\nc", result.Texts["name"]);
    }

    [Fact]
    public async Task Translate_ATextInAnotherLanguage_HasNoTexts()
    {
        var translator = Translator(_ => Json(Answer("""{"language":"other","texts":{"name":"Hühnchen"},"names":{}}""")));

        var result = await translator.TranslateAsync(Request(), Token);

        Assert.Equal(TextLanguage.Other, result.Language);
        Assert.Empty(result.Texts);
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
    public void AddMistralTranslation_RegistersTheTranslatorOnlyWithAKey()
    {
        static ServiceProvider Build(string? key)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Translation:ApiKey"] = key })
                .Build();
            var services = new ServiceCollection();
            Assert.Equal(key is not null, services.AddMistralTranslation(configuration));
            return services.BuildServiceProvider();
        }

        Assert.Null(Build(null).GetService<ITranslator>());
        Assert.IsType<MistralTranslator>(Build("key").GetService<ITranslator>());
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }
}
