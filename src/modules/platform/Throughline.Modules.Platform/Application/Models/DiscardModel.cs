using System.Text.Json;

namespace Throughline.Modules.Platform.Application.Models;

/// <param name="DeadLetterId">Wolverine's ID for the dead letter that was discarded</param>
/// <param name="DiscardedBy">The Entra object ID (<c>oid</c>) of the caller who discarded it</param>
/// <param name="OwnerId">The message's <c>ownerId</c>; null when the message has none</param>
/// <param name="SentAt">When the message was sent</param>
/// <param name="ExecutionTime">When a scheduled message was due to run; null for one that wasn't scheduled</param>
/// <param name="ReceivedAt">The address of the queue that received the message</param>
/// <param name="Source">The service that sent the message</param>
/// <param name="Message">The message, as the JSON Wolverine stored inside the envelope</param>
internal sealed record DiscardModel(
    Guid DeadLetterId,
    DateTimeOffset DiscardedAt,
    Guid DiscardedBy,
    string Reason,
    int? OwnerId,
    string MessageType,
    string? ExceptionType,
    string? ExceptionMessage,
    DateTimeOffset? SentAt,
    DateTimeOffset? ExecutionTime,
    string? ReceivedAt,
    string? Source,
    JsonElement? Message);
