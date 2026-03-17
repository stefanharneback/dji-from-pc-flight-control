using System.Net.WebSockets;
using System.Text;
using PcControl.Protocol;

var options = SimulatorOptions.Parse(args);
using var cancellationSource = new CancellationTokenSource();

Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellationSource.Cancel();
};

var simulator = new BridgeSimulator(options);

try
{
    await simulator.RunAsync(cancellationSource.Token);
    return 0;
}
catch (OperationCanceledException)
{
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Simulator failed: {exception.Message}");
    return 1;
}

sealed class BridgeSimulator
{
    private readonly SimulatorOptions _options;
    private readonly SimulatorState _state;

    public BridgeSimulator(SimulatorOptions options)
    {
        _options = options;
        _state = new SimulatorState(options.AircraftModel);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var socket = new ClientWebSocket();

        Console.WriteLine($"Connecting simulator to {_options.Endpoint}");
        await socket.ConnectAsync(_options.Endpoint, cancellationToken);
        Console.WriteLine("Connected. Press Ctrl+C to stop.");

        await SendHelloAsync(socket, cancellationToken);
        await SendConnectionStateAsync(socket, cancellationToken);
        await SendTelemetryAsync(socket, cancellationToken);

        using var periodicSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var periodicToken = periodicSource.Token;

        var receiveTask = ReceiveLoopAsync(socket, periodicSource, periodicToken);
        var telemetryTask = RunPeriodicAsync(
            TimeSpan.FromSeconds(1),
            async token =>
            {
                _state.Tick();
                await SendTelemetryAsync(socket, token);
            },
            periodicToken);
        var heartbeatTask = RunPeriodicAsync(
            TimeSpan.FromSeconds(5),
            token => SendHeartbeatAsync(socket, token),
            periodicToken);

        await receiveTask;
        periodicSource.Cancel();

        try
        {
            await Task.WhenAll(telemetryTask, heartbeatTask);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task ReceiveLoopAsync(
        ClientWebSocket socket,
        CancellationTokenSource shutdownSource,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && socket.State == WebSocketState.Open)
        {
            var rawMessage = await ReceiveTextAsync(socket, cancellationToken);
            if (rawMessage is null)
            {
                Console.WriteLine("PC server closed the connection.");
                shutdownSource.Cancel();
                return;
            }

            var envelope = BridgeJson.DeserializeEnvelope(rawMessage);
            switch (envelope.Type)
            {
                case ProtocolConstants.MessageTypes.Hello:
                {
                    var payload = BridgeJson.DeserializePayload<HelloPayload>(envelope);
                    Console.WriteLine($"PC hello: {payload.DeviceName} {payload.AppVersion}");
                    break;
                }

                case ProtocolConstants.MessageTypes.CommandRequest:
                {
                    var request = BridgeJson.DeserializePayload<CommandRequestPayload>(envelope);
                    Console.WriteLine($"Command requested: {request.Command}");

                    var result = _state.ApplyCommand(request);
                    await SendCommandResultAsync(socket, result, cancellationToken);
                    await SendConnectionStateAsync(socket, cancellationToken);
                    await SendTelemetryAsync(socket, cancellationToken);
                    break;
                }

                case ProtocolConstants.MessageTypes.Error:
                {
                    var payload = BridgeJson.DeserializePayload<ErrorPayload>(envelope);
                    Console.WriteLine($"PC error: {payload.Code} - {payload.Message}");
                    break;
                }

                case ProtocolConstants.MessageTypes.Heartbeat:
                    break;

                default:
                    Console.WriteLine($"Ignoring message type: {envelope.Type}");
                    break;
            }
        }
    }

    private async Task SendHelloAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var payload = new HelloPayload(
            ProtocolConstants.AndroidRole,
            _options.DeviceName,
            _options.AppVersion,
            ProtocolConstants.Commands.All,
            DateTimeOffset.UtcNow);

        await SendEnvelopeAsync(socket, ProtocolConstants.MessageTypes.Hello, payload, cancellationToken);
    }

    private async Task SendConnectionStateAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        await SendEnvelopeAsync(
            socket,
            ProtocolConstants.MessageTypes.ConnectionState,
            _state.ToConnectionStatePayload(),
            cancellationToken);
    }

    private async Task SendTelemetryAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        await SendEnvelopeAsync(
            socket,
            ProtocolConstants.MessageTypes.Telemetry,
            _state.ToTelemetryPayload(),
            cancellationToken);
    }

    private async Task SendHeartbeatAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        await SendEnvelopeAsync(
            socket,
            ProtocolConstants.MessageTypes.Heartbeat,
            new HeartbeatPayload(DateTimeOffset.UtcNow),
            cancellationToken);
    }

    private async Task SendCommandResultAsync(
        ClientWebSocket socket,
        CommandResultPayload payload,
        CancellationToken cancellationToken)
    {
        await SendEnvelopeAsync(
            socket,
            ProtocolConstants.MessageTypes.CommandResult,
            payload,
            cancellationToken);
    }

    private static async Task SendEnvelopeAsync<TPayload>(
        ClientWebSocket socket,
        string messageType,
        TPayload payload,
        CancellationToken cancellationToken)
    {
        var message = BridgeJson.Serialize(messageType, payload);
        var bytes = Encoding.UTF8.GetBytes(message);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
    }

    private static async Task<string?> ReceiveTextAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[4 * 1024];
        using var stream = new MemoryStream();

        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, cancellationToken);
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

    private static async Task RunPeriodicAsync(
        TimeSpan interval,
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(interval);

        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            await action(cancellationToken);
        }
    }
}

sealed class SimulatorState
{
    private readonly string _aircraftModel;
    private bool _isAirborne;
    private bool _isRecording;
    private int _tickCount;

    public SimulatorState(string aircraftModel)
    {
        _aircraftModel = aircraftModel;
    }

    public bool RcConnected { get; private set; } = true;

    public bool AircraftConnected { get; private set; } = true;

    public bool HomePointSet { get; private set; } = true;

    public string StatusMessage { get; private set; } = "Ready (simulated).";

    public int BatteryPercent { get; private set; } = 97;

    public int SatelliteCount { get; private set; } = 14;

    public double AltitudeMeters { get; private set; }

    public string FlightMode { get; private set; } = "GPS";

    public void Tick()
    {
        _tickCount++;

        if (_isAirborne)
        {
            AltitudeMeters = Math.Max(1.2, AltitudeMeters);
            FlightMode = "GPS";

            if (_tickCount % 30 == 0)
            {
                BatteryPercent = Math.Max(25, BatteryPercent - 1);
            }
        }
        else
        {
            AltitudeMeters = 0;
            FlightMode = "GPS";
        }
    }

    public ConnectionStatePayload ToConnectionStatePayload()
    {
        return new ConnectionStatePayload(
            BridgeConnected: true,
            RcConnected: RcConnected,
            AircraftConnected: AircraftConnected,
            HomePointSet: HomePointSet,
            AircraftModel: _aircraftModel,
            StatusMessage: StatusMessage,
            TimestampUtc: DateTimeOffset.UtcNow);
    }

    public TelemetryPayload ToTelemetryPayload()
    {
        return new TelemetryPayload(
            RcConnected: RcConnected,
            AircraftConnected: AircraftConnected,
            BatteryPercent: BatteryPercent,
            SatelliteCount: SatelliteCount,
            AltitudeMeters: AltitudeMeters,
            FlightMode: FlightMode,
            HomePointSet: HomePointSet,
            TimestampUtc: DateTimeOffset.UtcNow);
    }

    public CommandResultPayload ApplyCommand(CommandRequestPayload request)
    {
        var outcome = request.Command switch
        {
            var command when command == ProtocolConstants.Commands.RefreshStatus
                => Success(request, "Snapshot refresh requested."),

            var command when command == ProtocolConstants.Commands.Takeoff
                => Takeoff(request),

            var command when command == ProtocolConstants.Commands.Land
                => Land(request),

            var command when command == ProtocolConstants.Commands.ReturnToHome
                => ReturnToHome(request),

            var command when command == ProtocolConstants.Commands.CapturePhoto
                => Success(request, "Simulated photo captured."),

            var command when command == ProtocolConstants.Commands.StartRecording
                => StartRecording(request),

            var command when command == ProtocolConstants.Commands.StopRecording
                => StopRecording(request),

            _ => Failure(request, "unsupported_command", $"Unsupported command '{request.Command}'.")
        };

        return outcome;
    }

    private CommandResultPayload Takeoff(CommandRequestPayload request)
    {
        if (_isAirborne)
        {
            return Failure(request, "already_airborne", "Simulator is already airborne.");
        }

        _isAirborne = true;
        AltitudeMeters = 1.4;
        FlightMode = "AUTO_TAKEOFF";
        StatusMessage = "Simulated takeoff accepted.";
        return Success(request, "Simulated takeoff accepted.");
    }

    private CommandResultPayload Land(CommandRequestPayload request)
    {
        if (!_isAirborne)
        {
            return Failure(request, "not_airborne", "Simulator is already on the ground.");
        }

        _isAirborne = false;
        AltitudeMeters = 0;
        FlightMode = "AUTO_LANDING";
        StatusMessage = "Simulated landing accepted.";
        return Success(request, "Simulated landing accepted.");
    }

    private CommandResultPayload ReturnToHome(CommandRequestPayload request)
    {
        if (!_isAirborne)
        {
            return Failure(request, "not_airborne", "Simulator is not airborne.");
        }

        AltitudeMeters = Math.Max(AltitudeMeters, 1.8);
        FlightMode = "GO_HOME";
        StatusMessage = "Simulated return-to-home accepted.";
        return Success(request, "Simulated return-to-home accepted.");
    }

    private CommandResultPayload StartRecording(CommandRequestPayload request)
    {
        if (_isRecording)
        {
            return Failure(request, "already_recording", "Simulator is already recording.");
        }

        _isRecording = true;
        StatusMessage = "Simulated recording started.";
        return Success(request, "Simulated recording started.");
    }

    private CommandResultPayload StopRecording(CommandRequestPayload request)
    {
        if (!_isRecording)
        {
            return Failure(request, "not_recording", "Simulator is not recording.");
        }

        _isRecording = false;
        StatusMessage = "Simulated recording stopped.";
        return Success(request, "Simulated recording stopped.");
    }

    private static CommandResultPayload Success(CommandRequestPayload request, string message)
    {
        return new CommandResultPayload(
            request.RequestId,
            request.Command,
            true,
            null,
            message,
            DateTimeOffset.UtcNow);
    }

    private static CommandResultPayload Failure(CommandRequestPayload request, string errorCode, string message)
    {
        return new CommandResultPayload(
            request.RequestId,
            request.Command,
            false,
            errorCode,
            message,
            DateTimeOffset.UtcNow);
    }
}

sealed record SimulatorOptions(Uri Endpoint, string DeviceName, string AircraftModel, string AppVersion)
{
    private const string DefaultEndpoint = "ws://127.0.0.1:8787/ws";

    public static SimulatorOptions Parse(string[] args)
    {
        string endpoint = DefaultEndpoint;
        string deviceName = "Android Bridge Simulator";
        string aircraftModel = "Mavic Mini (Simulated)";
        string appVersion = "0.1.0-sim";

        foreach (var arg in args)
        {
            if (arg.StartsWith("--endpoint=", StringComparison.OrdinalIgnoreCase))
            {
                endpoint = arg["--endpoint=".Length..];
                continue;
            }

            if (arg.StartsWith("--device-name=", StringComparison.OrdinalIgnoreCase))
            {
                deviceName = arg["--device-name=".Length..];
                continue;
            }

            if (arg.StartsWith("--aircraft-model=", StringComparison.OrdinalIgnoreCase))
            {
                aircraftModel = arg["--aircraft-model=".Length..];
                continue;
            }

            if (arg.StartsWith("--app-version=", StringComparison.OrdinalIgnoreCase))
            {
                appVersion = arg["--app-version=".Length..];
                continue;
            }

            endpoint = arg;
        }

        return new SimulatorOptions(new Uri(endpoint, UriKind.Absolute), deviceName, aircraftModel, appVersion);
    }
}
