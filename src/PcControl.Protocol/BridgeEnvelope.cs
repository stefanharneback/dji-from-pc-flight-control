using System.Text.Json;

namespace PcControl.Protocol;

public sealed record BridgeEnvelope(
    int ProtocolVersion,
    string Type,
    JsonElement Payload);
