using Throughline.Modules.MasterData.Contracts.Events;

namespace Throughline.Modules.MasterData.Domain.Skus;

internal interface ISkuRepository
{
    /// <summary>
    ///     Whether the owner already has a SKU with this code, comparing stored codes ignoring case and surrounding
    ///     spaces
    /// </summary>
    Task<bool> ExistsAsync(int ownerId, SkuCode code, CancellationToken token);

    /// <summary>
    ///     Adds the SKU and publishes its announcement in the same save, so a SKU is announced if and only if it's
    ///     added
    /// </summary>
    /// <returns>
    ///     True when the SKU was added; false when the owner already had its code, in which case nothing was added
    ///     or announced
    /// </returns>
    Task<bool> AddAsync(Sku sku, SkuAddedIntegrationEvent skuAdded, CancellationToken token);
}
