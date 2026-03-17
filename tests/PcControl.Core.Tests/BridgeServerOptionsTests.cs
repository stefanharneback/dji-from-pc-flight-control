using PcControl.Core.Services;

namespace PcControl.Core.Tests;

public sealed class BridgeServerOptionsTests
{
    [Fact]
    public void ToPublicWebSocketUri_UsesResolvedHostForWildcardListenUrl()
    {
        var uri = BridgeServerOptions.ToPublicWebSocketUri(
            "http://0.0.0.0:8787",
            "/ws",
            () => "192.168.0.44");

        Assert.Equal("ws://192.168.0.44:8787/ws", uri.ToString());
    }

    [Fact]
    public void ToPublicWebSocketUri_PreservesConcreteHost()
    {
        var uri = BridgeServerOptions.ToPublicWebSocketUri(
            "http://127.0.0.1:8787",
            "/ws",
            () => "192.168.0.44");

        Assert.Equal("ws://127.0.0.1:8787/ws", uri.ToString());
    }
}
