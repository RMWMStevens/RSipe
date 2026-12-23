namespace RSipe.App.JoinRequests;

public static class JoinRequestSetup
{
    /// <summary>
    /// Registers the requests to join: storing and answering them, the notification and list mail about them, and the job
    /// that sends the list and deletes old requests. Part of the login (<c>LoginSetup</c>): without it there is nobody to
    /// invite.
    /// </summary>
    public static IServiceCollection AddJoinRequests(this IServiceCollection services)
    {
        services.AddScoped<JoinRequestOrchestrator>();
        services.AddScoped<JoinRequestNoticeOrchestrator>();
        services.AddSingleton<JoinRequestService>();
        services.AddHostedService(provider => provider.GetRequiredService<JoinRequestService>());
        return services;
    }
}
