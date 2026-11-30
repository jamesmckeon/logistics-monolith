using Microsoft.EntityFrameworkCore;
using Throughline.Modules.Receiving.Infrastructure.Common;
using Throughline.Modules.Receiving.Infrastructure.Db.Configurations;
using Throughline.Modules.Receiving.Infrastructure.Db.Models;

namespace Throughline.Modules.Receiving.Infrastructure.Db;

/// <summary>
///     A DbContext instance specifically for handling received integration events; avoids modifying the api of
///     ReceivingDbContext just for received integration events
/// </summary>
public sealed class EventSubscriberDbContext :
    DbContext
{
    public EventSubscriberDbContext(
        DbContextOptions<EventSubscriberDbContext> options) : base(options)
    {
    }

    internal DbSet<SkuRecord> Skus => Set<SkuRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(InfrastructureSettings.SchemaName);
        modelBuilder.ApplyConfiguration(new SkuRecordConfiguration());
    }
}