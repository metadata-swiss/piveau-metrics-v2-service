using System.Net;
using System.Net.Sockets;

namespace MetricsV2.Infrastructure.Http;

public interface IDnsResolver
{
    Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken);
}

public sealed class SystemDnsResolver : IDnsResolver
{
    public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) =>
        Dns.GetHostAddressesAsync(host, cancellationToken);
}

/// <summary>
/// Destination policy for outbound requests (SSRF protection). Blocks loopback, private, link-local,
/// carrier-grade NAT, documentation/benchmark, multicast, reserved and IPv6 transition ranges,
/// as well as internal host names.
/// </summary>
public sealed class OutboundDestinationPolicy(IEnumerable<string>? additionalBlockedHosts = null)
{
    private static readonly string[] BlockedSuffixes = [".localhost", ".local", ".internal", ".intranet", ".lan", ".home.arpa", ".corp"];
    private readonly string[] _blockedHosts = (additionalBlockedHosts ?? []).Select(h => h.Trim().TrimEnd('.').ToLowerInvariant()).Where(h => h.Length > 0).ToArray();

    public bool IsHostNameAllowed(string host, out string reason)
    {
        var h = host.Trim().TrimEnd('.').ToLowerInvariant();
        if (h.Length == 0) { reason = "Empty host."; return false; }
        if (h == "localhost" || BlockedSuffixes.Any(s => h.EndsWith(s, StringComparison.Ordinal)))
        { reason = "Host name refers to a local or internal destination."; return false; }
        if (_blockedHosts.Any(b => h == b || h.EndsWith("." + b, StringComparison.Ordinal)))
        { reason = "Host name is blocked by configuration."; return false; }
        if (!IPAddress.TryParse(h.Trim('[', ']'), out _) && !h.Contains('.'))
        { reason = "Single-label host names (intranet names) are not allowed."; return false; }
        reason = string.Empty;
        return true;
    }

    public bool IsAddressAllowed(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return false;

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return !(b[0] == 0                                   // 0.0.0.0/8
                || b[0] == 10                                    // 10/8
                || b[0] == 127                                   // loopback
                || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)    // 100.64/10 CGNAT
                || (b[0] == 169 && b[1] == 254)                  // link-local / cloud metadata
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)     // 172.16/12
                || (b[0] == 192 && b[1] == 0 && b[2] == 0)       // 192.0.0/24
                || (b[0] == 192 && b[1] == 0 && b[2] == 2)       // TEST-NET-1
                || (b[0] == 192 && b[1] == 168)                  // 192.168/16
                || (b[0] == 198 && (b[1] == 18 || b[1] == 19))   // benchmarking
                || (b[0] == 198 && b[1] == 51 && b[2] == 100)    // TEST-NET-2
                || (b[0] == 203 && b[1] == 0 && b[2] == 113)     // TEST-NET-3
                || b[0] >= 224);                                 // multicast, reserved, broadcast
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.IPv6None)) return false;
            if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast || address.IsIPv6UniqueLocal) return false;
            var b = address.GetAddressBytes();
            if (b[0] == 0x20 && b[1] == 0x02) return false;                          // 6to4 2002::/16
            if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0 && b[3] == 0) return false; // Teredo 2001::/32
            if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0d && b[3] == 0xb8) return false; // documentation
            if (b[0] == 0 && b[1] == 0x64 && b[2] == 0xff && b[3] == 0x9b) return false;    // NAT64 64:ff9b::/96
            if (b.Take(10).All(x => x == 0)) return false;                            // IPv4-compatible / unspecified
            return true;
        }

        return false;
    }
}

public sealed record UrlSafetyResult(bool Allowed, bool DnsFailed, string Reason)
{
    public static readonly UrlSafetyResult Ok = new(true, false, string.Empty);
    public static UrlSafetyResult Blocked(string reason) => new(false, false, reason);
}

/// <summary>Validates a URL before any request is made: scheme, credentials, port, host name and resolved addresses.</summary>
public sealed class UrlSafetyValidator(IDnsResolver dns, OutboundDestinationPolicy policy, IReadOnlyCollection<int> allowedPorts)
{
    public async Task<UrlSafetyResult> ValidateAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (!uri.IsAbsoluteUri) return UrlSafetyResult.Blocked("URL is not absolute.");
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return UrlSafetyResult.Blocked($"Scheme '{uri.Scheme}' is not allowed.");
        if (!string.IsNullOrEmpty(uri.UserInfo)) return UrlSafetyResult.Blocked("URLs with embedded credentials are not allowed.");
        if (!allowedPorts.Contains(uri.Port)) return UrlSafetyResult.Blocked($"Port {uri.Port} is not allowed.");

        var host = uri.DnsSafeHost;
        if (IPAddress.TryParse(host, out var literal))
            return policy.IsAddressAllowed(literal) ? UrlSafetyResult.Ok : UrlSafetyResult.Blocked("Destination address is in a prohibited range.");

        if (!policy.IsHostNameAllowed(host, out var reason)) return UrlSafetyResult.Blocked(reason);

        IPAddress[] addresses;
        try
        {
            addresses = await dns.ResolveAsync(host, cancellationToken).ConfigureAwait(false);
        }
        catch (SocketException)
        {
            return new UrlSafetyResult(false, true, "DNS resolution failed.");
        }

        if (addresses.Length == 0) return new UrlSafetyResult(false, true, "DNS resolution returned no addresses.");
        if (addresses.Any(a => !policy.IsAddressAllowed(a)))
            return UrlSafetyResult.Blocked("Host resolves to a prohibited address range.");
        return UrlSafetyResult.Ok;
    }
}

/// <summary>Thrown from the socket connect callback when the destination is prohibited at connect time.</summary>
public sealed class OutboundRequestBlockedException(string message) : IOException(message);
