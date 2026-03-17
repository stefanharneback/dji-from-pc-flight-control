using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PcControl.Core.Services;

public sealed class BridgeServerOptions
{
    public string ListenUrl { get; init; } = "http://0.0.0.0:8787";

    public string WebSocketPath { get; init; } = "/ws";

    public TimeSpan CommandTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public string AppVersion { get; init; } = "0.1.0";

    public static Uri ToWebSocketUri(string listenUrl, string webSocketPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(listenUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(webSocketPath);

        var builder = new UriBuilder(listenUrl);
        builder.Scheme = builder.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ? "wss" : "ws";
        builder.Path = webSocketPath.TrimStart('/');
        return builder.Uri;
    }

    public static Uri ToPublicWebSocketUri(
        string listenUrl,
        string webSocketPath,
        Func<string?>? hostResolver = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(listenUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(webSocketPath);

        var builder = new UriBuilder(listenUrl);
        builder.Host = IsWildcardHost(builder.Host)
            ? hostResolver?.Invoke() ?? TryResolveLocalIpv4Address() ?? IPAddress.Loopback.ToString()
            : builder.Host;
        builder.Scheme = builder.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ? "wss" : "ws";
        builder.Path = webSocketPath.TrimStart('/');
        return builder.Uri;
    }

    private static bool IsWildcardHost(string host)
    {
        return host.Equals("0.0.0.0", StringComparison.OrdinalIgnoreCase) ||
               host.Equals("::", StringComparison.OrdinalIgnoreCase) ||
               host.Equals("[::]", StringComparison.OrdinalIgnoreCase) ||
               host.Equals("+", StringComparison.OrdinalIgnoreCase) ||
               host.Equals("*", StringComparison.OrdinalIgnoreCase);
    }

    private static string? TryResolveLocalIpv4Address()
    {
        var candidates = NetworkInterface.GetAllNetworkInterfaces()
            .Where(static networkInterface =>
                networkInterface.OperationalStatus == OperationalStatus.Up &&
                networkInterface.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                networkInterface.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
            .SelectMany(static networkInterface => networkInterface.GetIPProperties().UnicastAddresses)
            .Select(static addressInfo => addressInfo.Address)
            .Where(static address =>
                address.AddressFamily == AddressFamily.InterNetwork &&
                !IPAddress.IsLoopback(address) &&
                !address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
            .OrderBy(static address => IsPrivateIpv4(address) ? 0 : 1)
            .ThenBy(static address => address.ToString(), StringComparer.Ordinal)
            .ToList();

        return candidates.FirstOrDefault()?.ToString();
    }

    private static bool IsPrivateIpv4(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes[0] == 10 ||
               (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
               (bytes[0] == 192 && bytes[1] == 168);
    }
}
