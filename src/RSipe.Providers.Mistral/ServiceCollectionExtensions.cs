using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RSipe.Lib.Import;
using RSipe.Lib.Translation;

namespace RSipe.Providers.Mistral;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="MistralTranslator"/> as the <see cref="ITranslator"/> and <see cref="MistralRecipeReader"/> as the
    /// <see cref="IRecipeReader"/>, with the settings under <c>Mistral</c>, when <c>Mistral:ApiKey</c> is set. Returns false, and
    /// registers nothing, when it is not: the app then starts without translating and without AI import.
    /// </summary>
    public static bool AddMistral(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(MistralOptions.Section);
        if (!(section.Get<MistralOptions>() ?? new MistralOptions()).HasKey)
            return false;

        services.Configure<MistralOptions>(section);
        // Each call times out by its own setting, not by HttpClient's default 100 s.
        services.AddHttpClient<ITranslator, MistralTranslator>(client => client.Timeout = Timeout.InfiniteTimeSpan);
        services.AddHttpClient<IRecipeReader, MistralRecipeReader>(client => client.Timeout = Timeout.InfiniteTimeSpan);
        return true;
    }
}
