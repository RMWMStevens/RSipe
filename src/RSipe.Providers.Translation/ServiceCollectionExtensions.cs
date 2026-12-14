using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RSipe.Lib.Translation;

namespace RSipe.Providers.Translation;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="MistralTranslator"/> as the <see cref="ITranslator"/>, with the settings under <c>Translation</c>, when
    /// <c>Translation:ApiKey</c> is set. Returns false, and registers nothing, when it is not: the app then starts without translating.
    /// </summary>
    public static bool AddMistralTranslation(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(MistralOptions.Section);
        if (!(section.Get<MistralOptions>() ?? new MistralOptions()).HasKey)
            return false;

        services.Configure<MistralOptions>(section);
        services.AddHttpClient<ITranslator, MistralTranslator>();
        return true;
    }
}
