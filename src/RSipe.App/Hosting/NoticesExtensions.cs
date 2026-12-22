namespace RSipe.App.Hosting;

public static class NoticesExtensions
{
    /// <summary>Where the app serves the licence notices and source credits.</summary>
    public const string Path = "/third-party-notices";

    private const string Resource = "RSipe.ThirdPartyNotices.md";

    /// <summary>Serves <c>THIRD-PARTY-NOTICES.md</c> as plain text, so the licences' notices go with the app.</summary>
    public static WebApplication MapThirdPartyNotices(this WebApplication app)
    {
        app.MapGet(Path, () => Results.Stream(
            typeof(NoticesExtensions).Assembly.GetManifestResourceStream(Resource)
                ?? throw new InvalidOperationException($"The resource {Resource} is missing: see RSipe.App.csproj."),
            "text/plain; charset=utf-8"));

        return app;
    }
}
