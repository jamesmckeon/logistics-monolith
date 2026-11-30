using Microsoft.EntityFrameworkCore;
using Throughline.Modules.Inventory.Domain.Common;
using Throughline.Modules.Inventory.Domain.Skus;
using Throughline.Modules.Inventory.Infrastructure.Common;

namespace Throughline.Modules.Inventory.Infrastructure.Db;

/// <summary>
///     A DbContext for handling received integration events; avoids modifying the repository interfaces of
///     InventoryDbContext just for Wolverine's handlers
/// </summary>
public sealed class SubscriberDbContext : DbContext
{
    public SubscriberDbContext(DbContextOptions<SubscriberDbContext> options) : base(options)
    {
    }

    internal DbSet<Sku> Skus => Set<Sku>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<EntityId>().HaveConversion<EntityIdValueConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(InfrastructureSettings.SchemaName);
        modelBuilder.ApplyConfiguration(new SkuConfiguration());
    }
}
