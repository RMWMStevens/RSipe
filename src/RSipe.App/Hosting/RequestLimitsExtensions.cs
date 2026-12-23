namespace RSipe.App.Hosting;

public static class RequestLimitsExtensions
{
    /// <summary>
    /// Registers the clock and <see cref="RequestLimits"/>, which the sign-in, the link import, the
    /// photo uploads, the product lookups and cooking times, the public share page and the join requests
    /// limit their requests with. Registered also with the login off.
    /// </summary>
    public static IServiceCollection AddRSipeRequestLimits(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<RequestLimits>();
        return services;
    }
}
