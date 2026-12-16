using RSipe.Providers.OpenFoodFacts;

namespace RSipe.App.Products;

public static class ProductSetup
{
    /// <summary>Registers the product source (Open Food Facts), its one-day memory and the product actions.</summary>
    public static WebApplicationBuilder AddRSipeProducts(this WebApplicationBuilder builder)
    {
        builder.Services.AddOpenFoodFacts(builder.Configuration);
        builder.Services.AddSingleton<ProductCache>();
        builder.Services.AddScoped<ProductLookups>();
        builder.Services.AddScoped<ProductOrchestrator>();
        return builder;
    }
}
