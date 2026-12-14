using RSipe.Providers.Translation;

namespace RSipe.App.Translations;

public static class TranslationSetup
{
    /// <summary>
    /// Registers the translation sweep and, when <c>Translation:ApiKey</c> is set, the provider. Without a key the app runs and
    /// shows every recipe as written; the sweep logs once that translation is off.
    /// </summary>
    public static WebApplicationBuilder AddRSipeTranslation(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.Configure<TranslationOptions>(builder.Configuration.GetSection(TranslationOptions.Section));
        services.AddSingleton<TranslationWake>();
        services.AddSingleton<TranslationBudget>();
        services.AddMistralTranslation(builder.Configuration);
        services.AddScoped<TranslationOrchestrator>();
        services.AddHostedService<TranslationSweepService>();
        return builder;
    }
}
