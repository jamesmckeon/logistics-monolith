using Throughline.Modules.Platform.Application.Models;

namespace Throughline.Modules.Platform.Application.DeadLetters;

/// <summary>
///     What came of a discard: every dead letter was discarded, or none was and these IDs are why
/// </summary>
internal sealed record DiscardOutcome
{
    private DiscardOutcome(
        IReadOnlyCollection<DiscardRecord> discards,
        IReadOnlyCollection<Guid> notFoundIds,
        IReadOnlyCollection<Guid> alreadyDiscardedIds,
        IReadOnlyCollection<Guid> replayQueuedIds)
    {
        Discards = discards;
        NotFoundIds = notFoundIds;
        AlreadyDiscardedIds = alreadyDiscardedIds;
        ReplayQueuedIds = replayQueuedIds;
    }

    /// <summary>
    ///     The discards made; empty when the discard was refused
    /// </summary>
    public IReadOnlyCollection<DiscardRecord> Discards { get; }

    /// <summary>
    ///     IDs that aren't dead letters and have never been discarded
    /// </summary>
    public IReadOnlyCollection<Guid> NotFoundIds { get; }

    public IReadOnlyCollection<Guid> AlreadyDiscardedIds { get; }

    /// <summary>
    ///     IDs of dead letters a replay has marked and Wolverine hasn't moved back yet
    /// </summary>
    public IReadOnlyCollection<Guid> ReplayQueuedIds { get; }

    public static DiscardOutcome Discarded(IReadOnlyCollection<DiscardRecord> discards) =>
        new(discards, [], [], []);

    public static DiscardOutcome Refused(
        IReadOnlyCollection<Guid> notFoundIds,
        IReadOnlyCollection<Guid> alreadyDiscardedIds,
        IReadOnlyCollection<Guid> replayQueuedIds) =>
        new([], notFoundIds, alreadyDiscardedIds, replayQueuedIds);
}
