namespace RSipe.Providers.Translation;

/// <summary>
/// The settings under <c>Translation</c>. On the server the key comes from <c>/etc/rsipe-com/app.env</c> as
/// <c>Translation__ApiKey</c>, never from the repo. Without a key the app starts and does not translate.
/// </summary>
public sealed class MistralOptions
{
    public const string Section = "Translation";

    public string ApiKey { get; set; } = "";

    /// <summary>The EU endpoint: the calls stay in the EU (docs.mistral.ai/inference/regional-inference).</summary>
    public string Endpoint { get; set; } = "https://api.eu.mistral.ai";

    /// <summary>Mistral Small 4, pinned by its dated id so a new default model can't change the translations unseen.</summary>
    public string Model { get; set; } = "mistral-small-2603";

    public int TimeoutSeconds { get; set; } = 90;

    public bool HasKey => !string.IsNullOrWhiteSpace(ApiKey);
}
