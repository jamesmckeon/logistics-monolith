using Microsoft.EntityFrameworkCore;
using Throughline.Common.Models;
using Throughline.Modules.Platform.Application.Common;
using Throughline.Modules.Platform.Application.DeadLetters;
using Throughline.Modules.Platform.Application.Models;
using Throughline.Modules.Platform.Infrastructure.Common;

namespace Throughline.Modules.Platform.Infrastructure.Db;

internal sealed class PlatformDbContext : DbContext, IDeadLetterStore
{
    // Public ctor is required by AddDbContext (EF resolves the context through DI); the type
    // itself stays internal, so the module boundary is unaffected.
    public PlatformDbContext(DbContextOptions<PlatformDbContext> options) : base(options)
    {
    }

    public DbSet<DeadLetterRecord> DeadLetters => Set<DeadLetterRecord>();

    public DbSet<DiscardRecord> Discards => Set<DiscardRecord>();

    public async Task<IReadOnlyCollection<DeadLetterRecord>> GetDeadLettersAsync(CancellationToken token) =>
        await DeadLetters.AsNoTracking().ToListAsync(token);

    public Task<DeadLetterRecord?> GetDeadLetterAsync(Guid deadLetterId, CancellationToken token)
    {
        return DeadLetters.AsNoTracking().SingleOrDefaultAsync(d => d.Id == deadLetterId, token);
    }

    public async Task<IReadOnlyCollection<Guid>> MarkForReplayAsync(
        IReadOnlyCollection<Guid> deadLetterIds, CancellationToken token)
    {
        var ids = deadLetterIds.ToArray();

        await using var transaction = await Database.BeginTransactionAsync(token);

        var found = await Database.SqlQuery<Guid>(
                $"""
                 SELECT d.id AS "Value" FROM wolverine.wolverine_dead_letters AS d
                 WHERE d.id = ANY({ids})
                 ORDER BY d.id
                 FOR UPDATE
                 """)
            .ToListAsync(token);

        var missingIds = ids.Except(found).ToArray();

        if (missingIds.Length > 0)
        {
            // The request's token may be the thing that was cancelled, so the rollback can't use it
            await transaction.RollbackAsync(CancellationToken.None);

            return missingIds;
        }

        await DeadLetters
            .Where(d => ids.Contains(d.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.Replayable, true), token);

        await transaction.CommitAsync(token);

        return [];
    }

    public async Task<DiscardOutcome> DiscardAsync(
        IReadOnlyCollection<Guid> deadLetterIds,
        string reason,
        Guid callerId,
        AppDateTime discardedAt,
        CancellationToken token)
    {
        var ids = deadLetterIds.ToArray();

        await using var transaction = await Database.BeginTransactionAsync(token);

        // Locks the dead letters, in ID order so two calls can't deadlock, so that a concurrent replay or discard of
        // the same ID waits for this transaction. A call that waited on a dead letter this one discards no longer
        // finds it once this commits (Read Committed), and finds its discard instead.
        var found = await Database.SqlQuery<Guid>(
                $"""
                 SELECT d.id AS "Value" FROM wolverine.wolverine_dead_letters AS d
                 WHERE d.id = ANY({ids})
                 ORDER BY d.id
                 FOR UPDATE
                 """)
            .ToListAsync(token);

        var missingIds = ids.Except(found).ToArray();

        var alreadyDiscardedIds = missingIds.Length == 0
            ? []
            : await Discards
                .Where(d => missingIds.Contains(d.DeadLetterId))
                .Select(d => d.DeadLetterId)
                .ToListAsync(token);

        var deadLetters = await DeadLetters.AsNoTracking().Where(d => found.Contains(d.Id)).ToListAsync(token);

        var notFoundIds = missingIds.Except(alreadyDiscardedIds).ToArray();
        var replayQueuedIds = deadLetters.Where(d => d.Replayable == true).Select(d => d.Id).ToArray();

        if (notFoundIds.Length > 0 || alreadyDiscardedIds.Count > 0 || replayQueuedIds.Length > 0)
        {
            // The request's token may be the thing that was cancelled, so the rollback can't use it
            await transaction.RollbackAsync(CancellationToken.None);

            return DiscardOutcome.Refused(notFoundIds, alreadyDiscardedIds, replayQueuedIds);
        }

        var discards = deadLetters
            .Select(d => ToDiscard(d, reason, callerId, discardedAt))
            .ToArray();

        // The discards are saved before the dead letters are deleted, both in this transaction, so a dead letter is
        // never deleted without its discard
        Discards.AddRange(discards);
        await SaveChangesAsync(token);

        await DeadLetters.Where(d => ids.Contains(d.Id)).ExecuteDeleteAsync(token);

        await transaction.CommitAsync(token);

        return DiscardOutcome.Discarded(discards);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(InfrastructureSettings.SchemaName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlatformDbContext).Assembly);
    }

    private static DiscardRecord ToDiscard(
        DeadLetterRecord deadLetter, string reason, Guid callerId, AppDateTime discardedAt)
    {
        var message = DeadLetterMessage.Read(deadLetter.Body);

        return new DiscardRecord
        {
            DeadLetterId = deadLetter.Id,
            DiscardedAt = discardedAt.Value,
            DiscardedBy = callerId,
            Reason = reason,
            OwnerId = DeadLetterMessage.ReadOwnerId(message),
            MessageType = deadLetter.MessageType,
            ExceptionType = deadLetter.ExceptionType,
            ExceptionMessage = deadLetter.ExceptionMessage,
            SentAt = deadLetter.SentAt,
            ExecutionTime = deadLetter.ExecutionTime,
            ReceivedAt = deadLetter.ReceivedAt,
            Source = deadLetter.Source,
            Message = message
        };
    }
}
