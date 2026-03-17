using System.Net.WebSockets;
using System.Text;
using PcControl.Core.Services;
using PcControl.Protocol;

namespace PcControl.Core.Tests;

public sealed class BridgeServerTests
{
    [Fact]
    public async Task BridgeServer_ReceivesTelemetryAndRoundTripsCommandResults()
    {
        await using var server = new BridgeServer(new BridgeServerOptions
        {
            ListenUrl = "http://127.0.0.1:0",
            CommandTimeout = TimeSpan.FromSeconds(3),
            AppVersion = "test-suite"
        });

        var telemetryReceived = new TaskCompletionSource<TelemetryPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.TelemetryReceived += payload => telemetryReceived.TrySetResult(payload);

        await server.StartAsync();

        using var client = new ClientWebSocket();
        await client.ConnectAsync(server.PublicWebSocketUri, CancellationToken.None);

        var pcHelloEnvelope = BridgeJson.DeserializeEnvelope(await ReceiveTextAsync(client));
        var pcHello = BridgeJson.DeserializePayload<HelloPayload>(pcHelloEnvelope);

        Assert.Equal(ProtocolConstants.PcRole, pcHello.Role);

        await SendTextAsync(client, BridgeJson.Serialize(
            ProtocolConstants.MessageTypes.Hello,
            new HelloPayload(
                ProtocolConstants.AndroidRole,
                "Android Bridge",
                "0.1.0",
                ProtocolConstants.Commands.All,
                DateTimeOffset.UtcNow)));

        await SendTextAsync(client, BridgeJson.Serialize(
            ProtocolConstants.MessageTypes.ConnectionState,
            new ConnectionStatePayload(
                true,
                true,
                true,
                true,
                "Mavic Mini",
                "Ready",
                DateTimeOffset.UtcNow)));

        await SendTextAsync(client, BridgeJson.Serialize(
            ProtocolConstants.MessageTypes.Telemetry,
            new TelemetryPayload(
                true,
                true,
                82,
                12,
                4.5,
                "GPS",
                true,
                DateTimeOffset.UtcNow)));

        var telemetry = await telemetryReceived.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(82, telemetry.BatteryPercent);

        var commandTask = server.SendCommandAsync(ProtocolConstants.Commands.Takeoff);
        var requestEnvelope = BridgeJson.DeserializeEnvelope(await ReceiveTextAsync(client));
        var requestPayload = BridgeJson.DeserializePayload<CommandRequestPayload>(requestEnvelope);

        Assert.Equal(ProtocolConstants.Commands.Takeoff, requestPayload.Command);

        await SendTextAsync(client, BridgeJson.Serialize(
            ProtocolConstants.MessageTypes.CommandResult,
            new CommandResultPayload(
                requestPayload.RequestId,
                requestPayload.Command,
                true,
                null,
                "Accepted by bridge",
                DateTimeOffset.UtcNow)));

        var result = await commandTask;

        Assert.True(result.Success);
        Assert.Equal("Accepted by bridge", result.Message);
    }

    private static async Task SendTextAsync(ClientWebSocket socket, string message)
    {
        var bytes = Encoding.UTF8.GetBytes(message);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None);
    }

    private static async Task<string> ReceiveTextAsync(ClientWebSocket socket)
    {
        var buffer = new byte[4 * 1024];
        using var stream = new MemoryStream();

        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
            stream.Write(buffer, 0, result.Count);

            if (result.EndOfMessage)
            {
                break;
            }
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
