using Throughline.Modules.Inventory.Domain.Common;
using Throughline.Modules.Inventory.Domain.Skus;

namespace Throughline.Modules.Inventory.Domain.Inventory;

internal interface IInventoryRepository
{
    Task<IReadOnlyCollection<SkuReceipt>> GetAvailableInventoryAsync(IEnumerable<EntityId> skuIds,
        CancellationToken token);

    Task<IReadOnlyCollection<Sku>> GetSkusByOwnerIdAsync(int ownerId, IEnumerable<string> skuCodes,
        CancellationToken token);

    Task<IReadOnlyCollection<Sku>> GetSkusByIdAsync(IEnumerable<EntityId> skuIds,
        CancellationToken token);

    void Add(SkuReceipt receipt);

    /// <summary>Adds the SKU unless its ID, or its owner's code, is already recorded.</summary>
    /// <returns>True when the SKU was added; false when it was already recorded</returns>
    Task<bool> AddSkuAsync(Sku sku, CancellationToken token);
}