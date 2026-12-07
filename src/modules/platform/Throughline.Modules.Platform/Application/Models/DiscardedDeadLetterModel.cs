namespace Throughline.Modules.Platform.Application.Models;

/// <param name="OwnerId">The message's <c>ownerId</c>; null when the message has none</param>
internal sealed record DiscardedDeadLetterModel(
    Guid DeadLetterId,
    string MessageType,
    int? OwnerId,
    DateTimeOffset DiscardedAt);
