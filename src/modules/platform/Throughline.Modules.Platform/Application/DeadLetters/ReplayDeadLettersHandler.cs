using Microsoft.Extensions.Logging;
using Throughline.Common.Results;
using Throughline.Modules.Platform.Application.Common;

namespace Throughline.Modules.Platform.Application.DeadLetters;

internal sealed class ReplayDeadLettersHandler
{
    public const string DeadLetterNotFoundCode = "DEAD_LETTER_NOT_FOUND";

    private readonly ILogger<ReplayDeadLettersHandler> _logger;
    private readonly IDeadLetterStore _store;

    public ReplayDeadLettersHandler(IDeadLetterStore store, ILogger<ReplayDeadLettersHandler> logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <summary>
    ///     Marks dead letters for replay; Wolverine moves each one back to its queue on a later poll. Every call
    ///     writes one log entry naming the caller: the IDs marked, or why the call was refused.
    /// </summary>
    /// <param name="callerId">The Entra object ID (<c>oid</c>) of the caller replaying the dead letters</param>
    /// <returns>
    ///     Success when every ID was marked; a validation failure listing every rule the request breaks; or a
    ///     not-found failure naming, with <see cref="DeadLetterNotFoundCode" />, each ID that isn't a dead letter.
    ///     Nothing is marked unless the result succeeds.
    /// </returns>
    public async Task<Result> ReplayDeadLettersAsync(
        Guid callerId,
        ReplayDeadLettersCommand command,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(command);

        var idsResult = command.Validate();

        if (!idsResult.Succeeded)
        {
            _logger.LogInformation("Refused to replay dead letters for caller {CallerId} as invalid: {Reasons}",
                callerId, string.Join(" ", idsResult.Errors.Select(e => e.Description)));

            return Result.Validation(idsResult.Errors);
        }

        var deadLetterIds = idsResult.Value;

        var missingIds = await _store.MarkForReplayAsync(deadLetterIds, token);

        if (missingIds.Count > 0)
        {
            _logger.LogInformation(
                "Refused to replay dead letters {DeadLetterIds} for caller {CallerId}: {ErrorCode} {MissingIds}",
                deadLetterIds, callerId, DeadLetterNotFoundCode, missingIds);

            return Result.NotFound(
                $"Dead letters not found ({DeadLetterNotFoundCode}): {string.Join(", ", missingIds)}");
        }

        _logger.LogInformation("Caller {CallerId} marked dead letters {DeadLetterIds} for replay",
            callerId, deadLetterIds);

        return Result.Success();
    }
}
