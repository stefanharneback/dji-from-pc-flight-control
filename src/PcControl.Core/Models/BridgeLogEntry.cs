namespace PcControl.Core.Models;

public sealed record BridgeLogEntry(
    DateTimeOffset TimestampUtc,
    string Level,
    string Message);
