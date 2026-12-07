using Microsoft.EntityFrameworkCore;
using Throughline.Modules.Platform.Application.Common;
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

    public async Task<IReadOnlyCollection<DeadLetterRecord>> GetDeadLettersAsync(CancellationToken token)
    {
        return await DeadLetters.AsNoTracking().ToListAsync(token);
    }

    public Task<DeadLetterRecord?> GetDeadLetterAsync(Guid deadLetterId, CancellationToken token)
    {
        return DeadLetters.AsNoTracking().SingleOrDefaultAsync(d => d.Id == deadLetterId, token);
    }

    // A replay marks every requested ID or none. The update and, when an ID is missing, the select that finds which
    // ones run in one transaction, so the select reads the rows the update saw. The update's row locks make a
    // concurrent discard of the same dead letter wait until this commits or rolls back. Two calls marking the same
    // ID both succeed: the flag is set twice, and Wolverine moves the row back once.
    public async Task<IReadOnlyCollection<Guid>> MarkForReplayAsync(
        IReadOnlyCollection<Guid> deadLetterIds, CancellationToken token)
    {
        await using var transaction = await Database.BeginTransactionAsync(token);

        var marked = await DeadLetters
            .Where(d => deadLetterIds.Contains(d.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.Replayable, true), token);

        if (marked == deadLetterIds.Count)
        {
            await transaction.CommitAsync(token);

            return [];
        }

        var found = await DeadLetters
            .Where(d => deadLetterIds.Contains(d.Id))
            .Select(d => d.Id)
            .ToListAsync(token);

        // The request's token may be the thing that was cancelled, so the rollback can't use it
        await transaction.RollbackAsync(CancellationToken.None);

        return deadLetterIds.Except(found).ToArray();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(InfrastructureSettings.SchemaName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlatformDbContext).Assembly);
    }
}
