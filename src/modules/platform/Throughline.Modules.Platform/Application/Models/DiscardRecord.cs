using System.Text.Json;

namespace Throughline.Modules.Platform.Application.Models;

/// <summary>
///     A row of <c>platform.dead_letter_discards</c>: a copy of a discarded dead letter, and who discarded it, when and
///     why. Discarding deletes the dead letter from Wolverine's table, so this is the only record of it.
/// </summary>
internal sealed class DiscardRecord
{
    public Guid DeadLetterId { get; init; }
    public DateTimeOffset DiscardedAt { get; init; }

    /// <summary>
    ///     The Entra object ID (<c>oid</c>) of the caller who discarded the dead letter
    /// </summary>
    public Guid DiscardedBy { get; init; }

    public required string Reason { get; init; }

    /// <summary>
    ///     The message's <c>ownerId</c>, read when the dead letter was discarded; null when the message has none
    /// </summary>
    public int? OwnerId { get; init; }

    public required string MessageType { get; init; }
    public string? ExceptionType { get; init; }
    public string? ExceptionMessage { get; init; }
    public DateTimeOffset? SentAt { get; init; }
    public DateTimeOffset? ExecutionTime { get; init; }
    public string? ReceivedAt { get; init; }
    public string? Source { get; init; }

    /// <summary>
    ///     The message, as the JSON Wolverine stored inside the envelope; null when the envelope carried none
    /// </summary>
    public JsonElement? Message { get; init; }
}
