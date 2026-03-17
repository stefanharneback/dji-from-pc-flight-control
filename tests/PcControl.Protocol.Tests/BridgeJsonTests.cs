using PcControl.Protocol;

namespace PcControl.Protocol.Tests;

public sealed class BridgeJsonTests
{
    [Fact]
    public void SerializeAndDeserialize_RoundTripsHelloPayload()
    {
        var original = new HelloPayload(
            ProtocolConstants.AndroidRole,
            "Pixel 7",
            "0.1.0",
            ProtocolConstants.Commands.All,
            DateTimeOffset.Parse("2026-03-14T12:00:00Z"));

        var json = BridgeJson.Serialize(ProtocolConstants.MessageTypes.Hello, original);
        var envelope = BridgeJson.DeserializeEnvelope(json);
        var payload = BridgeJson.DeserializePayload<HelloPayload>(envelope);

        Assert.Equal(ProtocolConstants.CurrentVersion, envelope.ProtocolVersion);
        Assert.Equal(ProtocolConstants.MessageTypes.Hello, envelope.Type);
        Assert.Equal(original.Role, payload.Role);
        Assert.Equal(original.DeviceName, payload.DeviceName);
        Assert.Equal(original.AppVersion, payload.AppVersion);
        Assert.Equal(original.TimestampUtc, payload.TimestampUtc);
        Assert.Equal(original.SupportedCommands, payload.SupportedCommands);
    }

    [Fact]
    public void DeserializeEnvelope_RejectsUnsupportedProtocolVersion()
    {
        const string json = """
            {
              "protocolVersion": 999,
              "type": "hello",
              "payload": {
                "role": "android-bridge",
                "deviceName": "Pixel 7",
                "appVersion": "0.1.0",
                "supportedCommands": [],
                "timestampUtc": "2026-03-14T12:00:00Z"
              }
            }
            """;

        var exception = Assert.Throws<InvalidOperationException>(() => BridgeJson.DeserializeEnvelope(json));

        Assert.Contains("Unsupported protocol version", exception.Message, StringComparison.Ordinal);
    }
}
