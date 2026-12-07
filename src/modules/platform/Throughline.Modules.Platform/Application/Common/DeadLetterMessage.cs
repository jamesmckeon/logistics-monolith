using System.Text.Json;
using Wolverine.Runtime.Serialization;

namespace Throughline.Modules.Platform.Application.Common;

/// <summary>
///     Reads the message inside a dead letter's envelope, without needing any module's message types
/// </summary>
internal static class DeadLetterMessage
{
    private const string OwnerIdProperty = "ownerId";

    /// <summary>
    ///     Unpacks the envelope Wolverine serialized into a dead letter's body and returns the message JSON inside it
    /// </summary>
    /// <returns>The message JSON; or null when the envelope carries no message</returns>
    public static JsonElement? Read(byte[] body)
    {
        var data = EnvelopeSerializer.Deserialize(body).Data;

        return data is null || data.Length == 0 ? null : JsonSerializer.Deserialize<JsonElement>(data);
    }

    /// <summary>
    ///     The owner the message is for: the first <c>ownerId</c> property, matched ignoring case, that holds a whole
    ///     number
    /// </summary>
    /// <returns>The owner ID; or null when the message isn't an object or has no such property</returns>
    public static int? ReadOwnerId(JsonElement? message)
    {
        if (message is not { ValueKind: JsonValueKind.Object } json)
        {
            return null;
        }

        foreach (var property in json.EnumerateObject())
        {
            if (string.Equals(property.Name, OwnerIdProperty, StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.Number
                && property.Value.TryGetInt32(out var ownerId))
            {
                return ownerId;
            }
        }

        return null;
    }
}
