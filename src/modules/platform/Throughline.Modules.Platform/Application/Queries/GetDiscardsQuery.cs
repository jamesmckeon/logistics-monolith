using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Throughline.Common.Results;
using Throughline.Modules.Platform.Application.DeadLetters;
using Throughline.Modules.Platform.Application.Models;
using Throughline.Modules.Platform.Infrastructure.Db;

namespace Throughline.Modules.Platform.Application.Queries;

internal sealed class GetDiscardsQuery
{
    private static readonly Expression<Func<DiscardRecord, DiscardModel>> ToModel = d => new DiscardModel(
        d.DeadLetterId,
        d.DiscardedAt,
        d.DiscardedBy,
        d.Reason,
        d.OwnerId,
        d.MessageType,
        d.ExceptionType,
        d.ExceptionMessage,
        d.SentAt,
        d.ExecutionTime,
        d.ReceivedAt,
        d.Source,
        d.Message);

    private readonly PlatformDbContext _db;

    public GetDiscardsQuery(PlatformDbContext db)
    {
        _db = db;
    }

    /// <summary>
    ///     Returns the discarded dead letters, newest first by when they were discarded. Discards made in the same
    ///     call share a time, so they're ordered by dead-letter ID.
    /// </summary>
    /// <param name="ownerId">
    ///     When given, only discards whose message carried this owner ID are returned; a discard whose message had no
    ///     owner ID is never returned for an owner. When null, every discard is returned.
    /// </param>
    /// <returns>The discards, which may be none</returns>
    public async Task<Result<ListModel<DiscardModel>>> GetDiscardsAsync(int? ownerId, CancellationToken token)
    {
        var discards = _db.Discards.AsNoTracking();

        if (ownerId is not null)
        {
            discards = discards.Where(d => d.OwnerId == ownerId);
        }

        var models = await discards
            .OrderByDescending(d => d.DiscardedAt)
            .ThenBy(d => d.DeadLetterId)
            .Select(ToModel)
            .ToArrayAsync(token);

        return new ListModel<DiscardModel>(models);
    }

    /// <summary>
    ///     Returns the discard of one dead letter, with the same details as <see cref="GetDiscardsAsync" />
    /// </summary>
    /// <returns>
    ///     The discard; or a not-found failure, with <see cref="DeadLetterErrorCodes.DiscardNotFound" />, when the dead
    ///     letter hasn't been discarded
    /// </returns>
    public async Task<Result<DiscardModel>> GetDiscardAsync(Guid deadLetterId, CancellationToken token)
    {
        var discard = await _db.Discards
            .AsNoTracking()
            .Where(d => d.DeadLetterId == deadLetterId)
            .Select(ToModel)
            .SingleOrDefaultAsync(token);

        return discard is null
            ? Result<DiscardModel>.NotFound($"Discard not found ({DeadLetterErrorCodes.DiscardNotFound}): {deadLetterId}")
            : discard;
    }
}
