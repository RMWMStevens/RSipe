using System.Net;
using System.Net.Sockets;

namespace RSipe.App.Import;

/// <summary>Decides whether the import may connect to an address.</summary>
public delegate bool AddressCheck(IPAddress address);

/// <summary>
/// Tells public internet addresses from the rest. A link import fetches a page for a member, so it
/// must never reach a machine inside a network: the server itself (loopback), the local network
/// (private ranges), the cloud's metadata address (169.254.169.254) and the like. An IPv6 address that
/// holds an IPv4 address (mapped, NAT64 or 6to4) counts as that IPv4 address.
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

    /// <summary>Returns <see langword="true"/> for an address on the public internet.</summary>
    public static bool IsPublic(IPAddress address)
    {
        if (address.AddressFamily == AddressFamily.InterNetwork)
            return IsPublic4(ToNumber(address));
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return false;
        if (address.IsIPv4MappedToIPv6)
            return IsPublic4(ToNumber(address.MapToIPv4()));

        var bytes = address.GetAddressBytes();
        if (address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.IPv6Loopback)
            || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast
            || (bytes[0] & 0xFE) == 0xFC)
        {
            return false;
        }

        // ::/96 (IPv4-compatible), 2001::/32 (Teredo) and 2001:db8::/32 (documentation).
        if (bytes[..12].All(value => value == 0)
            || (bytes[0] == 0x20 && bytes[1] == 0x01 && ((bytes[2] == 0 && bytes[3] == 0) || (bytes[2] == 0x0D && bytes[3] == 0xB8))))
        {
            return false;
        }

        // 64:ff9b::/96 (NAT64) holds the IPv4 address in its last 4 bytes, 2002::/16 (6to4) in bytes 2 to 5.
        if (bytes[0] == 0x00 && bytes[1] == 0x64 && bytes[2] == 0xFF && bytes[3] == 0x9B && bytes[4..12].All(value => value == 0))
            return IsPublic4(ToNumber(new IPAddress(bytes[12..])));
        if (bytes[0] == 0x20 && bytes[1] == 0x02)
            return IsPublic4(ToNumber(new IPAddress(bytes[2..6])));

        return true;
    }

    private static bool IsPublic4(uint address) => !Ranges4.Any(range => (address & range.Mask) == range.Network);

    private static uint ToNumber(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }
}
