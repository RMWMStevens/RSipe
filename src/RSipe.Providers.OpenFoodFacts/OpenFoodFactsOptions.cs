namespace RSipe.Providers.OpenFoodFacts;

/// <summary>
/// The settings under <c>OpenFoodFacts</c>. The defaults are the public site: it needs no key. A test points
/// <see cref="BaseAddress"/> and <see cref="ImageHost"/> at a fake.
/// </summary>
public sealed class OpenFoodFactsOptions
{
    public const string Section = "OpenFoodFacts";

    /// <summary>The name RSipe gives itself to Open Food Facts, who ask for an honest one.</summary>
    public const string UserAgent = "RSipe/1.0 (+https://rsipe.com)";

    public string BaseAddress { get; set; } = "https://world.openfoodfacts.org";

    /// <summary>The only host a photo is downloaded from.</summary>
    public string ImageHost { get; set; } = "images.openfoodfacts.org";

    /// <summary>The time one call, or one photo download, may take.</summary>
    public int TimeoutSeconds { get; set; } = 10;
}
