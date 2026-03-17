using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using PcControl.Core.Models;
using PcControl.Protocol;

namespace PcControl.Core.Services;

public sealed class BridgeServer : IAsyncDisposable
{
    private readonly BridgeServerOptions _options;
    private readonly object _sessionLock = new();
    private readonly ConcurrentDictionary<string, PendingCommand> _pendingCommands = new(StringComparer.Ordinal);
    private WebApplication? _application;
    private ClientSession? _clientSession;

    public BridgeServer(BridgeServerOptions? options = null)
    {
        _options = options ?? new BridgeServerOptions();
        PublicWebSocketUri = BridgeServerOptions.ToPublicWebSocketUri(_options.ListenUrl, _options.WebSocketPath);
    }

    public event Action<bool>? BridgeAvailabilityChanged;

    public event Action<BridgeLogEntry>? LogPublished;

    public event Action<HelloPayload>? HelloReceived;

    public event Action<ConnectionStatePayload>? ConnectionStateReceived;

    public event Action<TelemetryPayload>? TelemetryReceived;

    public event Action<ErrorPayload>? ErrorReceived;

    public bool IsRunning => _application is not null;

    public Uri PublicWebSocketUri { get; private set; }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_application is not null)
        {
            return;
        }

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls(_options.ListenUrl);

        var app = builder.Build();
        app.UseWebSockets();
        app.MapGet("/health", () => Results.Ok(new { status = "ok", websocket = PublicWebSocketUri.ToString() }));
        app.Map(_options.WebSocketPath, HandleWebSocketAsync);

        _application = app;
        await app.StartAsync(cancellationToken).ConfigureAwait(false);

        var activeUrl = app.Urls.OrderBy(static url => url, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(activeUrl))
        {
            PublicWebSocketUri = BridgeServerOptions.ToPublicWebSocketUri(activeUrl, _options.WebSocketPath);
        }

        PublishLog("info", $"Bridge server listening on {PublicWebSocketUri}");
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        var app = _application;
        _application = null;

        await ReplaceClientAsync(null, cancellationToken).ConfigureAwait(false);

        if (app is null)
        {
            return;
        }

        await app.StopAsync(cancellationToken).ConfigureAwait(false);
        await app.DisposeAsync().ConfigureAwait(false);
        PublishLog("info", "Bridge server stopped.");
    }

    public async Task<CommandResultPayload> SendCommandAsync(string command, CancellationToken cancellationToken = default)
    {
        if (!ProtocolConstants.Commands.All.Contains(command, StringComparer.Ordinal))
        {
            throw new InvalidOperationException($"Unsupported command '{command}'.");
        }

        var client = GetConnectedClientOrThrow();
        var request = new CommandRequestPayload(
            Guid.NewGuid().ToString("N"),
            command,
            DateTimeOffset.UtcNow);

        var pending = new PendingCommand(
            command,
            new TaskCompletionSource<CommandResultPayload>(TaskCreationOptions.RunContinuationsAsynchronously));

        if (!_pendingCommands.TryAdd(request.RequestId, pending))
        {
            throw new InvalidOperationException("Failed to register command request.");
        }

        try
        {
            await SendAsync(client, BridgeJson.Serialize(ProtocolConstants.MessageTypes.CommandRequest, request), cancellationToken)
                .ConfigureAwait(false);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(_options.CommandTimeout);

            await using var _ = timeoutCts.Token.Register(
                static state => ((TaskCompletionSource<CommandResultPayload>)state!).TrySetCanceled(),
                pending.Completion);

            return await pending.Completion.Task.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Command '{command}' timed out waiting for the Android bridge.");
        }
        finally
        {
            _pendingCommands.TryRemove(request.RequestId, out _);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }

    private async Task HandleWebSocketAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync().ConfigureAwait(false);
        var session = new ClientSession(Guid.NewGuid().ToString("N"), socket);

        await ReplaceClientAsync(session, context.RequestAborted).ConfigureAwait(false);

        var pcHello = new HelloPayload(
            ProtocolConstants.PcRole,
            Environment.MachineName,
            _options.AppVersion,
            ProtocolConstants.Commands.All,
            DateTimeOffset.UtcNow);

        await SendAsync(session, BridgeJson.Serialize(ProtocolConstants.MessageTypes.Hello, pcHello), context.RequestAborted)
            .ConfigureAwait(false);

        try
        {
            while (socket.State == WebSocketState.Open && !context.RequestAborted.IsCancellationRequested)
            {
                var rawMessage = await ReceiveTextAsync(socket, context.RequestAborted).ConfigureAwait(false);
                if (rawMessage is null)
                {
                    break;
                }

                await HandleIncomingMessageAsync(session, rawMessage, context.RequestAborted).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            await ReplaceClientAsync(null, context.RequestAborted, session).ConfigureAwait(false);
        }
    }

    private async Task HandleIncomingMessageAsync(ClientSession session, string rawMessage, CancellationToken cancellationToken)
    {
        BridgeEnvelope envelope;

        try
        {
            envelope = BridgeJson.DeserializeEnvelope(rawMessage);
        }
        catch (Exception exception)
        {
            PublishLog("error", $"Invalid envelope received: {exception.Message}");

            var errorPayload = new ErrorPayload(
                null,
                "invalid_envelope",
                exception.Message,
                DateTimeOffset.UtcNow);

            await SendAsync(session, BridgeJson.Serialize(ProtocolConstants.MessageTypes.Error, errorPayload), cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        switch (envelope.Type)
        {
            case ProtocolConstants.MessageTypes.Hello:
            {
                var payload = BridgeJson.DeserializePayload<HelloPayload>(envelope);
                HelloReceived?.Invoke(payload);
                PublishLog("info", $"Hello received from {payload.DeviceName} ({payload.AppVersion}).");
                break;
            }
            case ProtocolConstants.MessageTypes.ConnectionState:
            {
                var payload = BridgeJson.DeserializePayload<ConnectionStatePayload>(envelope);
                ConnectionStateReceived?.Invoke(payload);
                PublishLog("info", $"Connection state updated: RC={payload.RcConnected}, Aircraft={payload.AircraftConnected}.");
                break;
            }
            case ProtocolConstants.MessageTypes.Telemetry:
            {
                var payload = BridgeJson.DeserializePayload<TelemetryPayload>(envelope);
                TelemetryReceived?.Invoke(payload);
                break;
            }
            case ProtocolConstants.MessageTypes.CommandResult:
            {
                var payload = BridgeJson.DeserializePayload<CommandResultPayload>(envelope);
                if (_pendingCommands.TryGetValue(payload.RequestId, out var pending))
                {
                    pending.Completion.TrySetResult(payload);
                }

                PublishLog(
                    payload.Success ? "success" : "error",
                    $"{payload.Command}: {payload.Message}");
                break;
            }
            case ProtocolConstants.MessageTypes.Error:
            {
                var payload = BridgeJson.DeserializePayload<ErrorPayload>(envelope);
                ErrorReceived?.Invoke(payload);

                if (payload.RequestId is not null && _pendingCommands.TryGetValue(payload.RequestId, out var pending))
                {
                    var result = new CommandResultPayload(
                        payload.RequestId,
                        pending.Command,
                        false,
                        payload.Code,
                        payload.Message,
                        payload.TimestampUtc);

                    pending.Completion.TrySetResult(result);
                }

                PublishLog("error", payload.Message);
                break;
            }
            case ProtocolConstants.MessageTypes.Heartbeat:
                break;
            default:
                PublishLog("warn", $"Unknown message type '{envelope.Type}' received.");
                break;
        }
    }

    private async Task ReplaceClientAsync(
        ClientSession? replacement,
        CancellationToken cancellationToken,
        ClientSession? expectedCurrent = null)
    {
        ClientSession? previousSession;
        var availabilityChanged = false;

        lock (_sessionLock)
        {
            if (expectedCurrent is not null && !ReferenceEquals(_clientSession, expectedCurrent))
            {
                return;
            }

            previousSession = _clientSession;
            if (ReferenceEquals(previousSession, replacement))
            {
                return;
            }

            _clientSession = replacement;
            availabilityChanged = true;
        }

        if (previousSession is not null && !ReferenceEquals(previousSession, replacement))
        {
            try
            {
                if (previousSession.Socket.State == WebSocketState.Open)
                {
                    await previousSession.Socket.CloseAsync(
                            WebSocketCloseStatus.NormalClosure,
                            "Bridge session replaced.",
                            cancellationToken)
                        .ConfigureAwait(false);
                }
            }
            catch
            {
            }
            finally
            {
                previousSession.Dispose();
            }
        }

        if (availabilityChanged)
        {
            var isConnected = replacement is not null;
            BridgeAvailabilityChanged?.Invoke(isConnected);
            PublishLog("info", isConnected ? "Android bridge connected." : "Android bridge disconnected.");

            if (!isConnected)
            {
                FailPendingCommands("Android bridge disconnected before command completion.");
            }
        }
    }

    private ClientSession GetConnectedClientOrThrow()
    {
        lock (_sessionLock)
        {
            if (_clientSession is null || _clientSession.Socket.State != WebSocketState.Open)
            {
                throw new InvalidOperationException("Android bridge is not connected.");
            }

            return _clientSession;
        }
    }

    private async Task SendAsync(ClientSession session, string message, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(message);
        await session.SendGate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await session.Socket.SendAsync(
                    bytes,
                    WebSocketMessageType.Text,
                    endOfMessage: true,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            session.SendGate.Release();
        }
    }

    private static async Task<string?> ReceiveTextAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[4 * 1024];
        using var stream = new MemoryStream();

        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            stream.Write(buffer, 0, result.Count);

            if (result.EndOfMessage)
            {
                break;
            }
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private void PublishLog(string level, string message)
    {
        LogPublished?.Invoke(new BridgeLogEntry(DateTimeOffset.UtcNow, level, message));
    }

    private void FailPendingCommands(string message)
    {
        foreach (var pair in _pendingCommands.ToArray())
        {
            if (_pendingCommands.TryRemove(pair.Key, out var pending))
            {
                pending.Completion.TrySetException(new IOException(message));
            }
        }
    }

    private sealed record PendingCommand(
        string Command,
        TaskCompletionSource<CommandResultPayload> Completion);

    private sealed class ClientSession : IDisposable
    {
        public ClientSession(string id, WebSocket socket)
        {
            Id = id;
            Socket = socket;
        }

        public string Id { get; }

        public WebSocket Socket { get; }

        public SemaphoreSlim SendGate { get; } = new(1, 1);

        public void Dispose()
        {
            SendGate.Dispose();
            Socket.Dispose();
        }
    }
}
