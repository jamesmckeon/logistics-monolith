using Throughline.Common.Events;

namespace Throughline.Modules.MasterData.Contracts.Events;

/// <summary>
///     A SKU was added to the item master. Receiving and Inventory add it to their own copies; either may be told
///     about the same SKU more than once.
/// </summary>
/// <param name="SkuId">The SKU's ID in the item master, which the modules' copies use as their own</param>
/// <param name="Code">The SKU code as stored: upper case, without surrounding spaces</param>
/// <param name="CreatedBy">The Entra object ID (<c>oid</c>) of the caller who added the SKU</param>
public sealed record SkuAddedIntegrationEvent(
    int OwnerId,
    Guid SkuId,
    string Code,
    bool IsLotTracked,
    bool IsExpirationTracked,
    Guid? CreatedBy) : IntegrationEventBase(CreatedBy);
