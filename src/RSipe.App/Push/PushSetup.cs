using RSipe.Providers.WebPush;

namespace RSipe.App.Push;

public static class PushSetup
{
    /// <summary>Registers the freezer reminders: the sender, the keys and subscriptions, and the job that sends.</summary>
    public static WebApplicationBuilder AddRSipePush(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddWebPush();
        services.AddScoped<PushOrchestrator>();
        services.AddScoped<FreezerReminderOrchestrator>();
        services.AddSingleton<FreezerReminderService>();
        services.AddHostedService(provider => provider.GetRequiredService<FreezerReminderService>());
        return builder;
    }
}
