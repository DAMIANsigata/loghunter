using System.Net;
using LogHunter.Core.Models;

namespace LogHunter.Core.Detection;

/// <summary>Extra predicates used by rules that cannot be expressed as a simple property regex.</summary>
public static class Predicates
{
    public const string OffHours = "offhours";
    public const string PublicIp = "public_ip";

    private static readonly IPNetwork[] PrivateNetworks =
    {
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("127.0.0.0/8"),
        IPNetwork.Parse("169.254.0.0/16"),
        IPNetwork.Parse("100.64.0.0/10"),
        IPNetwork.Parse("0.0.0.0/8"),
        IPNetwork.Parse("224.0.0.0/4"),
        IPNetwork.Parse("::1/128"),
        IPNetwork.Parse("fe80::/10"),
        IPNetwork.Parse("fc00::/7"),
        IPNetwork.Parse("ff00::/8")
    };

    public static bool Matches(string predicate, LogEvent ev)
    {
        switch (predicate.ToLowerInvariant())
        {
            case OffHours:
                return IsOffHours(ev.TimeCreatedLocal);
            case PublicIp:
                return IsPublicAddress(ev.Property(18));
            default:
                // Unknown predicate: do not silently hide the event.
                return true;
        }
    }

    /// <summary>Business hours are 06:00-22:00 local time; everything else is "off hours".</summary>
    public static bool IsOffHours(DateTime localTime) => localTime.Hour < 6 || localTime.Hour >= 22;

    /// <summary>True when the string is a valid IP address that is not in a private, loopback, link-local or CGNAT range.</summary>
    public static bool IsPublicAddress(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim();
        if (s == "-" || s == "::" || s == "0.0.0.0") return false;
        if (!IPAddress.TryParse(s, out var ip)) return false;
        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 && ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        foreach (var net in PrivateNetworks)
        {
            if (net.Contains(ip)) return false;
        }
        return true;
    }

    private sealed class IPNetwork
    {
        private readonly IPAddress _network;
        private readonly int _prefix;

        private IPNetwork(IPAddress network, int prefix)
        {
            _network = network;
            _prefix = prefix;
        }

        public static IPNetwork Parse(string cidr)
        {
            var parts = cidr.Split('/');
            var addr = IPAddress.Parse(parts[0]);
            return new IPNetwork(addr, int.Parse(parts[1]));
        }

        public bool Contains(IPAddress address)
        {
            if (address.AddressFamily != _network.AddressFamily) return false;
            var a = address.GetAddressBytes();
            var n = _network.GetAddressBytes();
            var fullBytes = _prefix / 8;
            var remainingBits = _prefix % 8;
            for (var i = 0; i < fullBytes; i++)
            {
                if (a[i] != n[i]) return false;
            }
            if (remainingBits > 0)
            {
                var mask = (byte)(0xFF << (8 - remainingBits));
                if ((a[fullBytes] & mask) != (n[fullBytes] & mask)) return false;
            }
            return true;
        }
    }
}
