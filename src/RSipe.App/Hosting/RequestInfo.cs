using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace RSipe.App.Hosting;

/// <summary>
/// What the endpoints read from a request and set on a response: the client's key for the per-client
/// limits, the site's own address, and the <c>Retry-After</c> header.
/// </summary>
public static class RequestInfo
{
    /// <summary>
    /// The key the per-client limits count by: the address Apache passes on. Behind Cloudflare that is the
    /// visitor's, which Apache takes from CF-Connecting-IP (docs/features/login.md, Go-live steps). An IPv6 address
    /// counts by its /64 network, because one connection usually gets a whole /64.
    /// </summary>
    public static string ClientKey(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address is null)
            return "unknown";
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return address.ToString();

        var network = address.GetAddressBytes();
        Array.Clear(network, 8, 8);
        return $"{new IPAddress(network)}/64";
    }

    // Apache keeps the Host and sends X-Forwarded-Proto, so on the server this is https://rsipe.com.
    public static string SiteUrl(HttpRequest request) => $"{request.Scheme}://{request.Host}";

    /// <summary>Sets <c>Retry-After</c> in whole seconds, rounded up, at least 1.</summary>
    public static void SetRetryAfter(HttpContext context, TimeSpan wait) =>
        context.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
}
