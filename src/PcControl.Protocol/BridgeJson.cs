using System.Text.Json;

namespace PcControl.Protocol;

public static class BridgeJson
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public static JsonSerializerOptions Options => SerializerOptions;

    public static string Serialize<TPayload>(string messageType, TPayload payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageType);

        var payloadElement = JsonSerializer.SerializeToElement(payload, SerializerOptions);
        var envelope = new BridgeEnvelope(ProtocolConstants.CurrentVersion, messageType, payloadElement);
        return JsonSerializer.Serialize(envelope, SerializerOptions);
    }

    public static BridgeEnvelope DeserializeEnvelope(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        var envelope = JsonSerializer.Deserialize<BridgeEnvelope>(json, SerializerOptions)
            ?? throw new InvalidOperationException("Protocol envelope could not be deserialized.");

        if (envelope.ProtocolVersion != ProtocolConstants.CurrentVersion)
        {
            throw new InvalidOperationException(
                $"Unsupported protocol version '{envelope.ProtocolVersion}'. Expected '{ProtocolConstants.CurrentVersion}'.");
        }

        return envelope;
    }

    public static TPayload DeserializePayload<TPayload>(BridgeEnvelope envelope)
    {
        return envelope.Payload.Deserialize<TPayload>(SerializerOptions)
            ?? throw new InvalidOperationException(
                $"Payload for message type '{envelope.Type}' could not be deserialized to {typeof(TPayload).Name}.");
    }
}
