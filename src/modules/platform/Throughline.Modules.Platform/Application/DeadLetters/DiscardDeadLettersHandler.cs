using Microsoft.Extensions.Logging;
using Throughline.Common.Models;
using Throughline.Common.Results;
using Throughline.Modules.Platform.Application.Common;
using Throughline.Modules.Platform.Application.Models;

namespace Throughline.Modules.Platform.Application.DeadLetters;

internal sealed class DiscardDeadLettersHandler
{
    private readonly ILogger<DiscardDeadLettersHandler> _logger;
    private readonly IDeadLetterStore _store;

    public DiscardDeadLettersHandler(IDeadLetterStore store, ILogger<DiscardDeadLettersHandler> logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <summary>
    ///     Discards dead letters: each is removed from Wolverine's table and a record of it is kept, with who discarded
    ///     it, when and why. Every call writes one log entry naming the caller: the IDs discarded, or why the call was
    ///     refused.
    /// </summary>
    /// <param name="callerId">The Entra object ID (<c>oid</c>) of the caller discarding the dead letters</param>
    /// <returns>
    ///     The discards; a validation failure listing every rule the request breaks; a not-found failure naming, with
    ///     <see cref="DeadLetterErrorCodes.DeadLetterNotFound" />, each ID that isn't a dead letter and has never been
    ///     discarded; or, when every ID was found, a conflict naming each ID already discarded
    ///     (<see cref="DeadLetterErrorCodes.AlreadyDiscarded" />) or marked for replay
    ///     (<see cref="DeadLetterErrorCodes.ReplayQueued" />). Nothing is discarded unless the result succeeds.
    /// </returns>
    public async Task<Result<ListModel<DiscardedDeadLetterModel>>> DiscardDeadLettersAsync(
        Guid callerId,
        DiscardDeadLettersCommand command,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = command.Validate();

        if (!validation.Succeeded)
        {
            _logger.LogInformation("Refused to discard dead letters for caller {CallerId} as invalid: {Reasons}",
                callerId, string.Join(" ", validation.Errors.Select(e => e.Description)));

            return Result<ListModel<DiscardedDeadLetterModel>>.FromFailureResult(validation);
        }

        var outcome = await _store.DiscardAsync(
            command.DeadLetterIds, command.Reason, callerId, AppDateTime.Now, token);

        // An ID that doesn't exist is a fault in the request, so it's reported before any conflict
        if (outcome.NotFoundIds.Count > 0)
        {
            _logger.LogInformation(
                "Refused to discard dead letters {DeadLetterIds} for caller {CallerId}: {ErrorCode} {RefusedIds}",
                command.DeadLetterIds, callerId, DeadLetterErrorCodes.DeadLetterNotFound, outcome.NotFoundIds);

            return Result<ListModel<DiscardedDeadLetterModel>>.NotFound(
                $"Dead letters not found ({DeadLetterErrorCodes.DeadLetterNotFound}): {Join(outcome.NotFoundIds)}");
        }

        var conflicts = new List<string>();

        if (outcome.AlreadyDiscardedIds.Count > 0)
        {
            conflicts.Add(
                $"Dead letters already discarded ({DeadLetterErrorCodes.AlreadyDiscarded}): {Join(outcome.AlreadyDiscardedIds)}");
        }

        if (outcome.ReplayQueuedIds.Count > 0)
        {
            conflicts.Add(
                $"Dead letters marked for replay ({DeadLetterErrorCodes.ReplayQueued}): {Join(outcome.ReplayQueuedIds)}");
        }

        if (conflicts.Count > 0)
        {
            _logger.LogInformation("Refused to discard dead letters {DeadLetterIds} for caller {CallerId}: {Reasons}",
                command.DeadLetterIds, callerId, string.Join(" ", conflicts));

            return Result<ListModel<DiscardedDeadLetterModel>>.Conflict(conflicts.ToArray());
        }

        _logger.LogInformation("Caller {CallerId} discarded dead letters {DeadLetterIds}: {Reason}",
            callerId, command.DeadLetterIds, command.Reason);

        return new ListModel<DiscardedDeadLetterModel>(outcome.Discards
            .Select(d => new DiscardedDeadLetterModel(d.DeadLetterId, d.MessageType, d.OwnerId, d.DiscardedAt))
            .ToArray());
    }

    private static string Join(IEnumerable<Guid> ids) => string.Join(", ", ids);
}
