using Microsoft.EntityFrameworkCore;
using Npgsql;
using Throughline.Modules.Inventory.Domain.Common;
using Throughline.Modules.Inventory.Domain.Skus;
using Throughline.Modules.Inventory.Infrastructure.Db;
using Throughline.Modules.MasterData.Contracts.Events;
using Wolverine.Attributes;

namespace Throughline.Modules.Inventory.Infrastructure.Events;

[Transactional(typeof(SubscriberDbContext))]
public sealed class SkuAddedHandler
{
    public async Task Handle(
        SkuAddedIntegrationEvent message,
        SubscriberDbContext db,
        ILogger<SkuAddedHandler> logger,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(db);

        // owner on every log record while handling the message
        using var _ = logger.BeginScope("Owner {OwnerId}", message.OwnerId);

        logger.LogInformation(
            "Received SkuAddedIntegrationEvent for owner {OwnerId}, SKU {SkuCode}, SKU id {SkuId}",
            message.OwnerId, message.Code, message.SkuId);

        var sku = new Sku(EntityId.FromGuid(message.SkuId), message.OwnerId, message.Code);
        await db.Skus.AddAsync(sku, token);

        // A SKU announced more than once, even in separate messages handled at the same moment, is recorded once:
        // the repeat clashes with the primary key or the owner's code, and is discarded rather than retried
        // (InventoryExtensions).
        try
        {
            await db.SaveChangesAsync(token);

            logger.LogInformation("Added SKU {SkuCode}, SKU id {SkuId}, for owner {OwnerId}",
                message.Code, message.SkuId, message.OwnerId);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ix_skus_owner_id_code" or SkuConfiguration.PrimaryKeyName
            })
        {
            logger.LogInformation("SKU code {SkuCode} already exists for Owner id {OwnerId}, " +
                                  "possibly for a different id",
                message.Code, message.OwnerId);

            throw new SkuExistsException(
                $"SKU {message.Code}, SKU id {message.SkuId}, for owner {message.OwnerId} was already recorded");
        }
    }
}