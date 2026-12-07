using Throughline.Common.Results;
using Throughline.Modules.Platform.Application.Common;
using Throughline.Modules.Platform.Application.Models;

namespace Throughline.Modules.Platform.Application.Queries;

internal sealed class GetDeadLettersQuery
{
    private readonly IDeadLetterStore _store;

    public GetDeadLettersQuery(IDeadLetterStore store)
    {
        _store = store;
    }

    /// <summary>
    ///     Returns every dead letter in Wolverine's table that matches the filters, newest first by when the message
    ///     was sent, with dead letters that have no sent time last. The table is read once, through
    ///     <see cref="IDeadLetterStore.GetDeadLettersAsync" />, and the filters are applied after reading.
    /// </summary>
    /// <param name="ownerId">
    ///     When given, only dead letters whose message has an <c>ownerId</c> property (matched ignoring case) equal
    ///     to this owner ID are returned. A dead letter whose message has no owner ID is never returned for an
    ///     owner. When null, dead letters aren't filtered by owner.
    /// </param>
    /// <param name="exceptionMessage">
    ///     When given, only dead letters whose exception message contains this text, trimmed and ignoring case, are
    ///     returned. A dead letter with no exception message is never returned for a search. When null, empty or only
    ///     whitespace, dead letters aren't filtered by exception message.
    /// </param>
    /// <returns>
    ///     The matching dead letters, which may be none. Each carries Wolverine's ID, when the message was sent,
    ///     the message type, the exception type and message, whether a replay is queued (true only when
    ///     Wolverine's replayable flag is true) and the message: the JSON inside the envelope stored in the row's
    ///     body.
    /// </returns>
    public async Task<Result<ListModel<DeadLetterModel>>> GetDeadLettersAsync(
        int? ownerId, string? exceptionMessage, CancellationToken token)
    {
        var records = await _store.GetDeadLettersAsync(token);

        // A null SentAt sorts below any value, so descending order puts dead letters with no sent time last
        var deadLetters = records
            .Select(ToModel)
            .Where(d => ownerId is null || DeadLetterMessage.ReadOwnerId(d.Message) == ownerId)
            .Where(d => string.IsNullOrWhiteSpace(exceptionMessage)
                        || (d.ExceptionMessage?.Contains(exceptionMessage.Trim(), StringComparison.OrdinalIgnoreCase) ??
                            false))
            .OrderByDescending(d => d.SentAt)
            .ToArray();

        return new ListModel<DeadLetterModel>(deadLetters);
    }

    /// <summary>
    ///     Returns one dead letter from Wolverine's table, with the same details as
    ///     <see cref="GetDeadLettersAsync" />.
    /// </summary>
    /// <returns>
    ///     The dead letter; or a not-found failure when the table has no dead letter with
    ///     <paramref name="deadLetterId" />, including one that was discarded or already moved back by a replay
    /// </returns>
    public async Task<Result<DeadLetterModel>> GetDeadLetterAsync(Guid deadLetterId, CancellationToken token)
    {
        var record = await _store.GetDeadLetterAsync(deadLetterId, token);

        return record is null
            ? Result<DeadLetterModel>.NotFound($"Dead letter {deadLetterId} was not found.")
            : ToModel(record);
    }

    private static DeadLetterModel ToModel(DeadLetterRecord record) =>
        new(
            record.Id,
            record.SentAt,
            record.MessageType,
            record.ExceptionType,
            record.ExceptionMessage,
            record.Replayable == true,
            DeadLetterMessage.Read(record.Body));
}
