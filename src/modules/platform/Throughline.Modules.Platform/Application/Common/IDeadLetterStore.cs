using Throughline.Common.Models;
using Throughline.Modules.Platform.Application.DeadLetters;
using Throughline.Modules.Platform.Application.Models;

namespace Throughline.Modules.Platform.Application.Common;

/// <summary>
///     Reads Wolverine's dead-letter table directly, marks dead letters in it for replay, and discards them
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

    /// <summary>
    ///     Discards every one of <paramref name="deadLetterIds" />, or none of them, in one transaction: each dead letter
    ///     is copied to the discards, with its message JSON and owner, then deleted from Wolverine's table.
    /// </summary>
    /// <param name="callerId">The Entra object ID (<c>oid</c>) of the caller discarding the dead letters</param>
    /// <returns>
    ///     The discards made; or, when nothing was discarded, every requested ID that couldn't be, grouped by why: it
    ///     isn't a dead letter and has never been discarded, it has already been discarded, or it's marked for replay
    /// </returns>
    Task<DiscardOutcome> DiscardAsync(
        IReadOnlyCollection<Guid> deadLetterIds,
        string reason,
        Guid callerId,
        AppDateTime discardedAt,
        CancellationToken token);
}
