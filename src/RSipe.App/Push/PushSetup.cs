using RSipe.Providers.WebPush;

namespace RSipe.App.Push;

public static class PushSetup
{
    /// <summary>
    /// Registers the push: the sender, the keys and subscriptions, the job that sends the freezer reminders, the queue
    /// and service that send the invitation notices, and the notices of a finished photo import.
    /// </summary>
    public static WebApplicationBuilder AddRSipePush(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddWebPush();
        services.AddScoped<PushOrchestrator>();
        services.AddScoped<FreezerReminderOrchestrator>();
        services.AddSingleton<FreezerReminderService>();
        services.AddHostedService(provider => provider.GetRequiredService<FreezerReminderService>());
        services.AddSingleton<InviteNoticeQueue>();
        services.AddScoped<InviteNoticeOrchestrator>();
        services.AddScoped<ImportNoticeOrchestrator>();
        services.AddHostedService<InviteNoticeService>();
        return builder;
    }
}
