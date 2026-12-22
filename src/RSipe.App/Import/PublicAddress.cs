using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace RSipe.App.Import;

/// <summary>
/// Tells public internet addresses from the rest. A link import fetches a page for a member, so it
/// must never reach a machine inside a network: the server itself (loopback and its own addresses), the
/// local network (private ranges), the cloud's metadata address (169.254.169.254) and the like. An IPv6
/// address that holds an IPv4 address (mapped or NAT64) counts as that IPv4 address; of the other IPv6
/// addresses only global unicast (2000::/3) is public, minus the special ranges.
/// </summary>
public static class PublicAddress
{
    // IPv4 ranges that are not public: address, number of fixed bits (IANA special-purpose registry).
    private static readonly (string Address, int Bits)[] Blocked4 =
    [
        ("0.0.0.0", 8),
        ("10.0.0.0", 8),
        ("100.64.0.0", 10),
        ("127.0.0.0", 8),
        ("169.254.0.0", 16),
        ("172.16.0.0", 12),
        ("192.0.0.0", 24),
        ("192.0.2.0", 24),
        ("192.88.99.0", 24),
        ("192.168.0.0", 16),
        ("198.18.0.0", 15),
        ("198.51.100.0", 24),
        ("203.0.113.0", 24),
        ("224.0.0.0", 4),
        ("240.0.0.0", 4),
    ];

    private static readonly (uint Network, uint Mask)[] Ranges4 =
        [.. Blocked4.Select(range => (ToNumber(IPAddress.Parse(range.Address)), ~(uint.MaxValue >> range.Bits)))];

    /// <summary>
    /// What the link import may connect to: port 80 or 443 on a public address that is not one of this
    /// machine's own.
    /// </summary>
    public static bool MayConnect(IPAddress address, int port) => MayConnect(address, port, OwnAddresses());

    public static bool MayConnect(IPAddress address, int port, IEnumerable<IPAddress> own) =>
        port is 80 or 443 && IsPublic(address) && !own.Any(mine => Unwrap(mine).Equals(Unwrap(address)));

    /// <summary>Returns <see langword="true"/> for an address on the public internet.</summary>
    public static bool IsPublic(IPAddress address)
    {
        address = Unwrap(address);
        if (address.AddressFamily == AddressFamily.InterNetwork)
            return IsPublic4(ToNumber(address));
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return false;

        var bytes = address.GetAddressBytes();
        // Only global unicast, 2000::/3.
        if ((bytes[0] & 0xE0) != 0x20)
            return false;

        // Its special ranges (IANA IPv6 special-purpose registry): 2001::/23 (protocol assignments, Teredo
        // among them), 2001:db8::/32 and 3fff::/20 (documentation), 2002::/16 (6to4).
        var protocol = bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] <= 0x01;
        var documentation = (bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0D && bytes[3] == 0xB8)
            || (bytes[0] == 0x3F && bytes[1] == 0xFF && (bytes[2] & 0xF0) == 0);
        return !protocol && !documentation && !(bytes[0] == 0x20 && bytes[1] == 0x02);
    }

    // The IPv4 address inside a mapped (::ffff:0:0/96) or NAT64 (64:ff9b::/96) address, else the address itself.
    private static IPAddress Unwrap(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return address;
        if (address.IsIPv4MappedToIPv6)
            return address.MapToIPv4();

        var bytes = address.GetAddressBytes();
        return bytes is [0x00, 0x64, 0xFF, 0x9B, 0, 0, 0, 0, 0, 0, 0, 0, ..]
            ? new IPAddress(bytes[12..])
            : address;
    }

    // The addresses of this machine's network interfaces, read at each call: they can change while the app runs.
    private static IEnumerable<IPAddress> OwnAddresses() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .SelectMany(network => network.GetIPProperties().UnicastAddresses)
            .Select(unicast => unicast.Address);

    private static bool IsPublic4(uint address) => !Ranges4.Any(range => (address & range.Mask) == range.Network);

    private static uint ToNumber(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }
}
