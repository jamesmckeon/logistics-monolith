using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Throughline.Modules.MasterData.Contracts.Events;
using Throughline.Modules.Receiving.Infrastructure.Db;
using Throughline.Modules.Receiving.Infrastructure.Db.Configurations;
using Throughline.Modules.Receiving.Infrastructure.Db.Models;
using Wolverine.Attributes;

namespace Throughline.Modules.Receiving.Infrastructure.Events;

[Transactional(typeof(EventSubscriberDbContext))]
public sealed class SkuAddedHandler
{
    public async Task Handle(
        SkuAddedIntegrationEvent message,
        EventSubscriberDbContext db,
        ILogger<SkuAddedHandler> logger,
        CancellationToken token)
    {
        using var _ = logger.BeginScope("Owner {OwnerId}, SKU {SkuCode}, SKU id {SkuId}",
            message.OwnerId, message.Code, message.SkuId);

        var newSku = new SkuRecord
        {
            OwnerId = message.OwnerId,
            IsExpirationTracked = message.IsExpirationTracked,
            IsLotTracked = message.IsLotTracked,
            SkuCode = message.Code,
            SkuId = message.SkuId
        };

        await db.Skus.AddAsync(newSku, token);

        // A SKU announced more than once, even in separate messages handled at the same moment, is recorded once:
        // the repeat clashes with the primary key or the owner's code, and is discarded rather than retried
        // (ReceivingExtensions).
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
                ConstraintName: SkuRecordConfiguration.OwnerSkuCodeIndexName or SkuRecordConfiguration.PrimaryKeyName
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