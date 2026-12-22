using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RSipe.Providers.Mistral;

/// <summary>Why a call to Mistral's chat completions failed, as the translator and the reader both map it.</summary>
internal enum MistralFailure
{
    /// <summary>The key was refused (401, 403).</summary>
    Unauthorized,

    /// <summary>The API allowance is used up (402).</summary>
    CreditUsedUp,

    /// <summary>Too many calls (429).</summary>
    RateLimited,

    /// <summary>A network error or any other status.</summary>
    Unavailable,

    /// <summary>The call ran past its time-out.</summary>
    TimedOut,
}

/// <summary>A failed call. The message holds the status or the kind of error only, never a body.</summary>
internal sealed class MistralCallException(MistralFailure failure, string message, Exception? inner = null) : Exception(message, inner)
{
    public MistralFailure Failure { get; } = failure;
}

/// <summary>What the translator and the recipe reader share: one chat call, and the parts of its answer.</summary>
internal static class MistralChat
{
    /// <summary>
    /// The <c>max_tokens</c> of every call, so one request cannot run up a long answer. Far above the answer to a full call (about
    /// 10,000 tokens for 30,000 characters), because the docs do not say whether a model's thinking counts towards it.
    /// </summary>
    public const int MaxTokens = 32_000;

    public const string CutOffMessage = "The answer was cut off at max_tokens";

    /// <summary>Whether this choice of an answer stopped at <see cref="MaxTokens"/>: its text is then not whole.</summary>
    public static bool IsCutOff(JsonElement choice) =>
        choice.TryGetProperty("finish_reason", out var reason) && reason.ValueKind == JsonValueKind.String
        && reason.GetString() is "length" or "model_length";

    /// <summary>
    /// Posts <paramref name="body"/> to the chat completions of the endpoint in <paramref name="settings"/> and returns the
    /// answer's text. Throws a <see cref="MistralCallException"/> when the call fails.
    /// </summary>
    public static async Task<string> PostAsync(
        HttpClient http, MistralOptions settings, JsonObject body, int timeoutSeconds, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(settings.Endpoint), "/v1/chat/completions"))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);

        HttpResponseMessage response;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        try
        {
            response = await http.SendAsync(message, timeout.Token);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            var failure = timeout.IsCancellationRequested ? MistralFailure.TimedOut : MistralFailure.Unavailable;
            throw new MistralCallException(failure, "The call did not finish: " + exception.GetType().Name, exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw new MistralCallException(FailureOf(response.StatusCode), $"The provider answered {(int)response.StatusCode}");

            return await response.Content.ReadAsStringAsync(cancellationToken);
        }
    }

    private static MistralFailure FailureOf(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => MistralFailure.Unauthorized,
        HttpStatusCode.PaymentRequired => MistralFailure.CreditUsedUp,
        HttpStatusCode.TooManyRequests => MistralFailure.RateLimited,
        _ => MistralFailure.Unavailable,
    };

    // A model's message content is a string, or (Flash) a list of chunks: the "text" chunks are joined and the "thinking" ones are skipped, never kept or logged.
    internal static string? ContentText(JsonElement content)
    {
        if (content.ValueKind == JsonValueKind.String)
            return content.GetString();

        if (content.ValueKind != JsonValueKind.Array)
            return null;

        var text = new StringBuilder();
        foreach (var chunk in content.EnumerateArray())
        {
            if (chunk.ValueKind == JsonValueKind.Object
                && chunk.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == "text"
                && chunk.TryGetProperty("text", out var part) && part.ValueKind == JsonValueKind.String)
            {
                text.Append(part.GetString());
            }
        }

        return text.Length == 0 ? null : text.ToString();
    }

    // Control characters other than a line break are dropped, as the editor's rules do not allow them.
    internal static string Clean(string text) => string.Concat(text.Where(character => !char.IsControl(character) || character == '\n')).Trim();
}
