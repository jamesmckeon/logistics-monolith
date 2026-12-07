using Throughline.Modules.Platform.Application.Models;

namespace Throughline.Modules.Platform.Application.Common;

/// <summary>
///     Reads Wolverine's dead-letter table directly, and marks dead letters in it for replay
/// </summary>
internal interface IDeadLetterStore
{
    /// <summary>
    ///     Every dead letter in the table, read in one query, in no particular order
    /// </summary>
    Task<IReadOnlyCollection<DeadLetterRecord>> GetDeadLettersAsync(CancellationToken token);

    /// <summary>
    ///     The dead letter with <paramref name="deadLetterId" />, or null when the table has none
    /// </summary>
    Task<DeadLetterRecord?> GetDeadLetterAsync(Guid deadLetterId, CancellationToken token);

    /// <summary>
    ///     Marks every one of <paramref name="deadLetterIds" /> for replay, or none of them. Wolverine moves a marked
    ///     dead letter back to its queue on a later poll.
    /// </summary>
    /// <returns>
    ///     The requested IDs that aren't dead letters; when any are, nothing was marked. Empty when every ID was
    ///     marked for replay.
    /// </returns>
    Task<IReadOnlyCollection<Guid>> MarkForReplayAsync(IReadOnlyCollection<Guid> deadLetterIds, CancellationToken token);
}
