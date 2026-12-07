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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(InfrastructureSettings.SchemaName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlatformDbContext).Assembly);
    }
}