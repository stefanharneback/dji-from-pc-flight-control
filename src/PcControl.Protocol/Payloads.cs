namespace PcControl.Protocol;

public sealed record HelloPayload(
    string Role,
    string DeviceName,
    string AppVersion,
    IReadOnlyList<string> SupportedCommands,
    DateTimeOffset TimestampUtc);

public sealed record HeartbeatPayload(DateTimeOffset TimestampUtc);

public sealed record ConnectionStatePayload(
    bool BridgeConnected,
    bool RcConnected,
    bool AircraftConnected,
    bool HomePointSet,
    string? AircraftModel,
    string? StatusMessage,
    DateTimeOffset TimestampUtc);

public sealed record TelemetryPayload(
    bool RcConnected,
    bool AircraftConnected,
    int? BatteryPercent,
    int? SatelliteCount,
    double? AltitudeMeters,
    string? FlightMode,
    bool HomePointSet,
    DateTimeOffset TimestampUtc);

public sealed record CommandRequestPayload(
    string RequestId,
    string Command,
    DateTimeOffset TimestampUtc);

public sealed record CommandResultPayload(
    string RequestId,
    string Command,
    bool Success,
    string? ErrorCode,
    string Message,
    DateTimeOffset TimestampUtc);

public sealed record ErrorPayload(
    string? RequestId,
    string Code,
    string Message,
    DateTimeOffset TimestampUtc);
