using Microsoft.EntityFrameworkCore;
using Npgsql;
using Throughline.Modules.MasterData.Contracts.Events;
using Throughline.Modules.MasterData.Domain.ProductLines;
using Throughline.Modules.MasterData.Domain.Skus;
using Throughline.Modules.MasterData.Infrastructure.Common;
using Throughline.Modules.MasterData.Infrastructure.Db.Configurations;
using Throughline.Modules.MasterData.Infrastructure.Db.Models;
using Wolverine.EntityFrameworkCore;

namespace Throughline.Modules.MasterData.Infrastructure.Db;

internal sealed class MasterDataDbContext : DbContext, ISkuRepository, IProductLineProvider
{
    private readonly IDbContextOutbox _outbox;

    // Public ctor is required by AddDbContext (EF resolves the context through DI); the type
    // itself stays internal, so the module boundary is unaffected.
    public MasterDataDbContext(DbContextOptions<MasterDataDbContext> options, IDbContextOutbox outbox)
        : base(options)
    {
        _outbox = outbox;
    }

    public DbSet<OwnerRecord> Owners => Set<OwnerRecord>();
    public DbSet<ProductLineRecord> ProductLines => Set<ProductLineRecord>();
    public DbSet<SkuRecord> Skus => Set<SkuRecord>();

    // Compares on the database, so a product line stored in another case still matches
    public Task<string?> FindCodeAsync(int ownerId, string productLine, CancellationToken token)
    {
        var normalized = productLine.Trim().ToUpperInvariant();

        return ProductLines.AsNoTracking()
            .Where(p => p.OwnerId == ownerId && p.Code.Trim().ToUpper() == normalized)
            .Select(p => p.Code)
            .SingleOrDefaultAsync(token);
    }

    // Stored codes are normalized here too: a SKU added by hand before Throughline added them may not be upper case
    // or trimmed. The comparison can't use the owner and code index, so the whole table is scanned: a few
    // milliseconds at 25,000 SKUs, which is acceptable for an add made by a person at a screen.
    public Task<bool> ExistsAsync(int ownerId, SkuCode code, CancellationToken token) =>
        Skus.AsNoTracking()
            .AnyAsync(s => s.OwnerId == ownerId && s.Code.Trim().ToUpper() == code.Value, token);

    public async Task<bool> AddAsync(Sku sku, SkuAddedIntegrationEvent skuAdded, CancellationToken token)
    {
        Skus.Add(new SkuRecord
        {
            SkuId = sku.Id,
            OwnerId = sku.OwnerId,
            Code = sku.Code.Value,
            ProductLine = sku.ProductLine,
            IsLotTracked = sku.IsLotTracked,
            IsExpirationTracked = sku.IsExpirationTracked,
            CartonQuantity = sku.Quantities.CartonQuantity,
            PalletQuantity = sku.Quantities.PalletQuantity,
            CreatedOn = sku.CreatedOn.Value,
            CreatedBy = sku.CreatedBy
        });

        // The announcement is stored in the same transaction as the SKU, so it's sent if and only if the SKU is added
        _outbox.Enroll(this);
        await _outbox.PublishAsync(skuAdded);

        try
        {
            await _outbox.SaveChangesAndFlushMessagesAsync(token);

            return true;
        }
        // Two requests adding the same code for an owner can both pass ExistsAsync; the unique constraint on owner and
        // code lets only one of them add it. Every code Throughline adds is normalized, so the constraint sees them
        // as equal.
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: SkuRecordConfiguration.OwnerCodeConstraintName
            })
        {
            return false;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(InfrastructureSettings.SchemaName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MasterDataDbContext).Assembly);
    }
}
