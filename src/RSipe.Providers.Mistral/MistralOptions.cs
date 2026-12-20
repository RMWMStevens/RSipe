namespace RSipe.Providers.Mistral;

/// <summary>
/// The settings under <c>Mistral</c>. On the server the key comes from <c>/etc/rsipe-com/app.env</c> as
/// <c>Mistral__ApiKey</c>, never from the repo. Without a key the app starts and does not use Mistral (no translations).
/// </summary>
public sealed class MistralOptions
{
    public const string Section = "Mistral";

    public string ApiKey { get; set; } = "";

    /// <summary>The EU endpoint: the calls stay in the EU (docs.mistral.ai/inference/regional-inference).</summary>
    public string Endpoint { get; set; } = "https://api.eu.mistral.ai";

    /// <summary>
    /// Mistral 5 Flash, a public preview model (mistral-5-flash is on the EU endpoint). It refuses a <c>temperature</c> of 0, so the
    /// request sends none.
    /// </summary>
    public string Model { get; set; } = "mistral-5-flash";

    /// <summary>
    /// The <c>reasoning_effort</c> sent with a translation call, passed on as written (the Flash test of 2026-12-20 ran <c>low</c> and
    /// <c>high</c>). Blank sends none, which is Flash's default effort. Another task gets a setting of its own.
    /// </summary>
    public string TranslationReasoningEffort { get; set; } = "";

    public int TimeoutSeconds { get; set; } = 90;

    public bool HasKey => !string.IsNullOrWhiteSpace(ApiKey);
}
