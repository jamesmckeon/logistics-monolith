using Throughline.Modules.Inventory.Domain.Common;
using Throughline.Modules.Inventory.Domain.Inventory;
using Throughline.Modules.Inventory.Domain.Skus;
using Throughline.Modules.Inventory.Infrastructure.Db;
using Throughline.Modules.MasterData.Contracts.Events;
using Wolverine.Attributes;

namespace Throughline.Modules.Inventory.Infrastructure.Events;

[Transactional(typeof(InventoryDbContext))]
public sealed class SkuAddedHandler
{
    public async Task Handle(
        SkuAddedIntegrationEvent message,
        InventoryDbContext db,
        ILogger<SkuAddedHandler> logger,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(db);

        IInventoryRepository inventoryRepository = db;

        // owner on every log record while handling the message
        using var _ = logger.BeginScope("Owner {OwnerId}", message.OwnerId);

        logger.LogInformation(
            "Received SkuAddedIntegrationEvent for owner {OwnerId}, SKU {SkuCode}, SKU id {SkuId}",
            message.OwnerId, message.Code, message.SkuId);

        var added = await inventoryRepository.AddSkuAsync(
            new Sku(EntityId.FromGuid(message.SkuId), message.OwnerId, message.Code), token);

        if (added)
        {
            logger.LogInformation(
                "Added SKU {SkuCode}, SKU id {SkuId}, for owner {OwnerId}",
                message.Code, message.SkuId, message.OwnerId);
        }
        else
        {
            logger.LogInformation(
                "SKU {SkuCode}, SKU id {SkuId}, for owner {OwnerId} was already recorded; nothing changed",
                message.Code, message.SkuId, message.OwnerId);
        }
    }
}
