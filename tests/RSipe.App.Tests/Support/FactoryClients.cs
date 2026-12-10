using Microsoft.AspNetCore.Mvc.Testing;
using RSipe.App.Security;

namespace RSipe.App.Tests.Support;

public static class FactoryClients
{
    /// <summary>
    /// Returns a client that is signed in as the synthetic user <paramref name="displayName"/>,
    /// through the Development sign-in's cookie. The user is added at its first call. Works on
    /// <see cref="AppFactory"/> and on a factory made from it with <c>WithWebHostBuilder</c>.
    /// </summary>
    public static HttpClient CreateClientFor(this WebApplicationFactory<Program> factory, string displayName)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", $"{DevelopmentSignIn.CookieName}={Uri.EscapeDataString(displayName)}");
        return client;
    }
}
