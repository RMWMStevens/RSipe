namespace RSipe.Providers.Mistral;

/// <summary>
/// The settings under <c>Mistral</c>. On the server the key comes from <c>/etc/rsipe-com/app.env</c> as
/// <c>Mistral__ApiKey</c>, never from the repo. Without a key the app starts and does not use Mistral (no translations, no AI import).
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
    /// <c>high</c>). Blank sends none, which is Flash's default effort.
    /// </summary>
    public string TranslationReasoningEffort { get; set; } = "";

    public int TimeoutSeconds { get; set; } = 90;

    /// <summary>
    /// The <c>reasoning_effort</c> sent with a photo or text import. <c>low</c> by default: on a stained, turned page <c>low</c>,
    /// <c>high</c> and the default made the same kind of word errors, and <c>low</c> took 71 s against 140 s (Flash test, 2026-12-20).
    /// Blank sends none.
    /// </summary>
    public string ImportReasoningEffort { get; set; } = "low";

    /// <summary>
    /// The seconds one photo or text import may take. It stays under Apache's <c>ProxyTimeout</c> of 30 s
    /// (<c>deploy/rsipe-com-ssl.conf</c>), which cuts the request first. The slowest page of the answer key run took 21.7 s. The same
    /// stained page took 71 s in the earlier Flash test (plain text, no schema), so a read can pass this limit. To allow more, give
    /// <c>/api/v1/import/</c> a longer proxy time-out in that file.
    /// </summary>
    public int ImportTimeoutSeconds { get; set; } = 25;

    public bool HasKey => !string.IsNullOrWhiteSpace(ApiKey);
}
