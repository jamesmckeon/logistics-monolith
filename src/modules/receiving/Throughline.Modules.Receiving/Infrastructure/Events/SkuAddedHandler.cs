using Microsoft.Extensions.Logging;
using Throughline.Modules.MasterData.Contracts.Events;
using Throughline.Modules.Receiving.Infrastructure.Db;
using Wolverine.Attributes;

namespace Throughline.Modules.Receiving.Infrastructure.Events;

[Transactional(typeof(ReceivingDbContext))]
public sealed class SkuAddedHandler
{
    public async Task Handle(
        SkuAddedIntegrationEvent message,
        ReceivingDbContext db,
        ILogger<SkuAddedHandler> logger,
        CancellationToken token)
    {
    }
}