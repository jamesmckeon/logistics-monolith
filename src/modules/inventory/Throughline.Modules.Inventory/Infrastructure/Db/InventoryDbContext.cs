using Microsoft.EntityFrameworkCore;
using Throughline.Modules.Inventory.Domain.Allocation;
using Throughline.Modules.Inventory.Domain.Common;
using Throughline.Modules.Inventory.Domain.Inventory;
using Throughline.Modules.Inventory.Domain.Owners;
using Throughline.Modules.Inventory.Domain.Skus;
using Throughline.Modules.Inventory.Infrastructure.Common;

namespace Throughline.Modules.Inventory.Infrastructure.Db;

public sealed class InventoryDbContext :
    DbContext, IOrderAllocationRepository, IInventoryRepository, IOwnerProvider
{
    private readonly ILogger<InventoryDbContext> _logger;

    public InventoryDbContext(
        DbContextOptions<InventoryDbContext> options,
        ILogger<InventoryDbContext> logger) : base(options)
    {
        _logger = logger;
    }

    internal DbSet<OrderAllocation> Orders => Set<OrderAllocation>();
    internal DbSet<Sku> Skus => Set<Sku>();
    internal DbSet<SkuReceipt> SkuReceipts => Set<SkuReceipt>();
    internal DbSet<Owner> Owners => Set<Owner>();

    async Task<IReadOnlyCollection<SkuReceipt>> IInventoryRepository.GetAvailableInventoryAsync(
        IEnumerable<EntityId> skuIds, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(skuIds);

        var ids = skuIds.Select(s => s.Value).ToArray();
        if (!ids.Any())
        {
            return Array.Empty<SkuReceipt>().ToList().AsReadOnly();
        }

        return await SkuReceipts.FromSql(
                $"""
                 SELECT r.* FROM inventory.sku_receipts AS r
                 WHERE r.sku_id = ANY({ids})
                   AND r.quantity_available > 0
                 ORDER BY r.received_on
                 FOR UPDATE
                 """)
            .OrderBy(r => r.ReceivedOn)
            .ToListAsync(token);
    }

    async Task<IReadOnlyCollection<Sku>> IInventoryRepository.GetSkusByOwnerIdAsync(
        int ownerId, IEnumerable<string> skuCodes, CancellationToken token)
    {
        var codes = skuCodes.ToArray();
        if (!codes.Any())
        {
            return Array.Empty<Sku>().ToList().AsReadOnly();
        }

        return await Skus.Where(s => s.OwnerId == ownerId && codes.Any(a => a == s.Code))
            .ToListAsync(token);
    }

    async Task<IReadOnlyCollection<Sku>> IInventoryRepository.GetSkusByIdAsync(
        IEnumerable<EntityId> skuIds, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(skuIds);

        var skuIdsArray = skuIds.ToArray();

        if (!skuIdsArray.Any())
        {
            return [];
        }

        return await Skus.Where(s => skuIdsArray.Contains(s.Id))
            .ToListAsync(token);
    }

    void IInventoryRepository.Add(SkuReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        SkuReceipts.Add(receipt);
    }

    async Task<bool> IInventoryRepository.AddSkuAsync(Sku sku, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(sku);

        // A SKU announced more than once, even in separate messages or at the same moment, is recorded once and the
        // repeat is a no-op, not an error. A repeat clashes with the primary key, the owner's code or both, and one
        // ON CONFLICT target can name only one of them, so there's no target: it no-ops on every unique constraint
        // on inventory.skus, which today are only those two. A new unique constraint here needs the same decision.
        var added = await Database.ExecuteSqlAsync(
            $"""
             INSERT INTO inventory.skus (sku_id, owner_id, code)
             VALUES ({sku.Id.Value}, {sku.OwnerId}, {sku.Code})
             ON CONFLICT DO NOTHING
             """, token);

        return added == 1;
    }

    void IOrderAllocationRepository.Add(OrderAllocation order)
    {
        ArgumentNullException.ThrowIfNull(order);

        Orders.Add(order);
    }

    async Task<OrderAllocation?> IOrderAllocationRepository.GetByOrderIdAsync(int ownerId, Guid orderId,
        CancellationToken token)
    {
        return await Orders.FirstOrDefaultAsync(o => o.OwnerId == ownerId && o.Id == orderId, token);
    }

    async Task<IReadOnlyCollection<OrderAllocation>> IOrderAllocationRepository.GetAllByOrderIdAsync(
        IEnumerable<Guid> orderIds)
    {
        ArgumentNullException.ThrowIfNull(orderIds);

        var orderIdsArray = orderIds.ToArray();

        if (!orderIdsArray.Any())
        {
            return [];
        }

        var orders = await Orders.Where(o => orderIdsArray.Any(a => a == o.Id)).ToListAsync();
        return orders.AsReadOnly();
    }

    async Task<IReadOnlyCollection<OrderAllocation>> IOrderAllocationRepository.GetWorklistAsync(
        int ownerId, AllocationWorklist worklist, int batchSize, CancellationToken token)
    {
        var released = worklist == AllocationWorklist.Backordered;

        var orders = await Orders
            .Where(o => o.OwnerId == ownerId &&
                        !o.Allocating &&
                        o.OrderLines.Any(l => l.QuantityAllocated < l.QuantityRequested) &&
                        (o.LastUpdated != null) == released)
            .OrderBy(o => o.OrderCreatedOn)
            .ThenBy(o => o.Id)
            .Take(batchSize)
            .ToListAsync(token);

        return orders.AsReadOnly();
    }

    async Task<Owner?> IOwnerProvider.GetOwnerByIdAsync(int ownerId, CancellationToken token)
    {
        return await Owners.SingleOrDefaultAsync(o => o.Id == ownerId, token);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<EntityId>().HaveConversion<EntityIdValueConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("inventory");

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(InventoryDbContext).Assembly);
    }
}