using RSipe.Providers.Mistral;

namespace RSipe.App.Translations;

public static class TranslationSetup
{
    /// <summary>
    /// Registers the translation sweep and, when <c>Mistral:ApiKey</c> is set, the Mistral provider (the translator and the recipe
    /// reader of the AI import). Without a key the app runs and shows every recipe as written; the sweep logs once that
    /// translation and AI import are off.
    /// </summary>
    public static WebApplicationBuilder AddRSipeTranslation(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.Configure<TranslationOptions>(builder.Configuration.GetSection(TranslationOptions.Section));
        services.AddSingleton<TranslationWake>();
        services.AddSingleton<TranslationBudget>();
        services.AddSingleton<ITranslationCheck, TranslationCheck>();
        services.AddMistral(builder.Configuration);
        services.AddScoped<TranslationOrchestrator>();
        services.AddScoped<CorrectionOrchestrator>();
        services.AddHostedService<TranslationSweepService>();
        return builder;
    }
}
