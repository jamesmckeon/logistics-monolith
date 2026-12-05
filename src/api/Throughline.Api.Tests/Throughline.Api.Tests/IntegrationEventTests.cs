using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Throughline.Api.Tests.Common;
using Throughline.Api.Tests.Common.Auth;
using Throughline.Api.Tests.Inventory;
using Throughline.Api.Tests.Ordering;
using Throughline.Common.Models;
using Throughline.Common.Presentation.Auth;
using Throughline.Modules.Inventory.Application.Models;
using Throughline.Modules.Inventory.Domain.Common;
using Throughline.Modules.Inventory.Domain.Skus;
using Throughline.Modules.Inventory.Infrastructure.Db;
using Throughline.Modules.MasterData.Contracts.Events;
using Throughline.Modules.MasterData.Infrastructure.Db;
using Throughline.Modules.MasterData.Presentation;
using Throughline.Modules.Ordering.Application.CreateOrder;
using Throughline.Modules.Ordering.Contracts.Events;
using Throughline.Modules.Ordering.Contracts.Models;
using Throughline.Modules.Ordering.Presentation;
using Throughline.Modules.Receiving.Application.ReceiveDelivery.Models;
using Throughline.Modules.Receiving.Contracts.Events;
using Throughline.Modules.Receiving.Contracts.Models;
using Throughline.Modules.Receiving.Domain.Inventory;
using Throughline.Modules.Receiving.Domain.Locations;
using Throughline.Modules.Receiving.Infrastructure.Db;
using Throughline.Modules.Receiving.Infrastructure.Db.Models;
using Throughline.Modules.Receiving.Presentation;
using Wolverine;
using Wolverine.Tracking;
using OrderingOrdersDbContext = Throughline.Modules.Ordering.Infrastructure.Orders.OrdersDbContext;
using InventorySkuAddedHandler = Throughline.Modules.Inventory.Infrastructure.Events.SkuAddedHandler;
using InventorySkuExistsException = Throughline.Modules.Inventory.Infrastructure.Events.SkuExistsException;
using ReceivingSkuAddedHandler = Throughline.Modules.Receiving.Infrastructure.Events.SkuAddedHandler;
using ReceivingSkuExistsException = Throughline.Modules.Receiving.Infrastructure.Events.SkuExistsException;

namespace Throughline.Api.Tests;

[Category("Integration")]
internal sealed class IntegrationEventTests : IntegrationTestsBase
{
    // The Receiving:DefaultLocations in appsettings.json; this class doesn't override them
    private static readonly ReceivingLocation[] DefaultReceivingLocations =
    [
        new(new("HOLD-01"), LocationTypes.Hold),
        new(new("EXC-01"), LocationTypes.ReceivingException),
        new(new("BULK-01"), LocationTypes.Bulk)
    ];

    // Each module's handler for a message has its own local queue (MultipleHandlerBehavior.Separated)
    private static readonly Uri InventorySkuAddedQueue =
        new("local://throughline.modules.inventory.infrastructure.events.skuaddedhandler/");

    private static readonly Uri ReceivingSkuAddedQueue =
        new("local://throughline.modules.receiving.infrastructure.events.skuaddedhandler/");

    protected override bool UsesServiceBus => true;

    // These tests span the modules (e.g. POST to Ordering -> OrderConfirmed -> Inventory), so every schema must
    // exist. Master data's changelog checks other modules' tables before one of its changes, so it comes last.
    protected override async Task MigrateAsync()
    {
        await _testFactory.MigrateAsync<OrderingOrdersDbContext>();
        await _testFactory.MigrateAsync<InventoryDbContext>();
        await _testFactory.MigrateAsync<ReceivingDbContext>();
        await _testFactory.MigrateAsync<MasterDataDbContext>();
    }

    [Test]
    public async Task OrdersToInventory_OrderConfirmed_HandledByInventory()
    {
        var ownerId = 1;
        var createOrderCommand = TestCreateOrderCommand();

        await SeedInventorySkus(createOrderCommand, ownerId);

        CreateOrderResponse? result = null;

        Func<IMessageContext, Task> postOrder = async _ =>
        {
            var response = await OrderingTests.PostOrderAsync(_client, createOrderCommand, ownerId);
            result = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();
        };

        await _testFactory.Services.TrackActivity()
            .IncludeExternalTransports()
            .ExecuteAndWaitAsync(postOrder);

        Assert.That(result, Is.Not.Null);

        var inventoryOrder = await GetInventoryOrder(result.OrderId, ownerId);

        Assert.That(inventoryOrder, Is.Not.Null);

        Assert.Multiple(() =>
        {
            Assert.That(inventoryOrder.OrderId, Is.EqualTo(result.OrderId));
            Assert.That(inventoryOrder.OwnerId, Is.EqualTo(result.OwnerId));
            Assert.That(inventoryOrder.AllocationStatus, Is.EqualTo("Confirmed"));
        });

        await AssertOrderCreatedByCaller(result.OrderId);
    }

    [Test]
    public async Task ReceivingToInventory_PalletsReceived_InventoryCreatesReceipts()
    {
        var ownerId = 1;
        var now = AppDateTime.Now;

        await using var scope = _testFactory.Services.CreateAsyncScope();
        var inventoryDbContext = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        var skuWithInventory = new Sku(EntityId.Create(), ownerId, "SKU1");
        var otherSku = new Sku(EntityId.Create(), ownerId, "SKU2");

        await inventoryDbContext.Skus.AddRangeAsync(skuWithInventory, otherSku);
        await inventoryDbContext.SaveChangesAsync();

        var locationId = "TESTLOCATION";
        var holdReasonCode = "TESTHOLDCODE";

        var allocatablePallet = new SubmittedPallet("LPN1", skuWithInventory.Code, 1, locationId);
        // should be received as a receiving exception and not included in integration event
        var palletWithoutSku = new SubmittedPallet("LPN2", "SKU3", 1, locationId);
        // should be received as held and not included in integration event
        var heldPallet = new SubmittedPallet(
            "LPN3", skuWithInventory.Code, 1, locationId, null, null, holdReasonCode);

        var command = new ReceiveDeliveryCommand(
            Guid.NewGuid(), Guid.NewGuid(), "TestReference", "TestBol", "SCAC",
            "TestTrailer", "TestContainer", "TestShipper", [allocatablePallet, heldPallet, palletWithoutSku]);

        var receivingContext = scope.ServiceProvider.GetRequiredService<ReceivingDbContext>();

        var carrierScac = new CarrierRecord
        {
            CarrierId = 1,
            CarrierName = "Test Carrier",
            ScacCode = command.CarrierScac
        };

        await receivingContext.Carriers.AddAsync(carrierScac);

        var locations = command.Pallets
            .Select(p => new ReceivingLocation(new(p.LocationId), LocationTypes.Bulk))
            .Concat(DefaultReceivingLocations)
            .Distinct()
            .ToArray();
        await receivingContext.Locations.AddRangeAsync(locations);

        var skus = new[] { skuWithInventory, otherSku }
            .Select(p => new SkuRecord
            {
                OwnerId = ownerId,
                SkuCode = new(p.Code),
                SkuId = Guid.NewGuid(),
                IsExpirationTracked = false,
                IsLotTracked = false
            }).ToArray();
        await receivingContext.Skus.AddRangeAsync(skus);

        await receivingContext.SaveChangesAsync();

        await _testFactory.Services.ExecuteAndWaitAsync(async _ => { await PostDeliveryReceipt(command, ownerId); });

        var receipts = await inventoryDbContext.SkuReceipts.ToListAsync();
        var receipt = receipts.Single();
        var deliveryReceipt = await receivingContext.DeliveryReceipts.AsNoTracking().SingleAsync();
        var submission = await receivingContext.DeliverySubmissions.AsNoTracking().SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(receipt.QuantityAllocated, Is.Zero);
            Assert.That(receipt.QuantityAvailable, Is.EqualTo(1));
            Assert.That(receipt.ReceivedOn, Is.GreaterThanOrEqualTo(now));
            Assert.That(receipt.CreatedBy, Is.EqualTo(TestTokens.CallerId));
            Assert.That(deliveryReceipt.CreatedBy, Is.EqualTo(TestTokens.CallerId));
            Assert.That(submission.CreatedBy, Is.EqualTo(TestTokens.CallerId));
        });
    }

    [Test]
    public async Task MasterDataToInventory_SkuAdded_RecordedByInventory()
    {
        const int ownerId = 1;
        await SeedMasterDataProductLine(ownerId, "OUTERWEAR");

        await _testFactory.Services.ExecuteAndWaitAsync(async _ =>
        {
            await PostSku(ownerId, "HF-20417", "OUTERWEAR");
        });

        await using var scope = _testFactory.Services.CreateAsyncScope();
        var masterSku = await scope.ServiceProvider.GetRequiredService<MasterDataDbContext>().Skus
            .AsNoTracking().SingleAsync();
        var inventorySku = await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Skus
            .AsNoTracking().SingleAsync();

        Assert.That((inventorySku.Id.Value, inventorySku.OwnerId, inventorySku.Code),
            Is.EqualTo((masterSku.SkuId, ownerId, "HF-20417")));
    }

    [TearDown]
    public async Task TearDown()
    {
        await ResetAsync();
    }

    private async Task ResetAsync()
    {
        await using var scope = _testFactory.Services.CreateAsyncScope();

        var inventoryContext = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        await inventoryContext.Orders.ExecuteDeleteAsync();
        await inventoryContext.SkuReceipts.ExecuteDeleteAsync();
        await inventoryContext.Skus.ExecuteDeleteAsync();

        var receivingContext = scope.ServiceProvider.GetRequiredService<ReceivingDbContext>();
        await receivingContext.DeliveryReceipts.ExecuteDeleteAsync();
        await receivingContext.DeliverySubmissions.ExecuteDeleteAsync();
        await receivingContext.Carriers.ExecuteDeleteAsync();
        await receivingContext.HoldReasons.ExecuteDeleteAsync();
        await receivingContext.Locations.ExecuteDeleteAsync();
        await receivingContext.ReceiptNumberCounters.ExecuteDeleteAsync();
        await receivingContext.Skus.ExecuteDeleteAsync();

        var masterDataContext = scope.ServiceProvider.GetRequiredService<MasterDataDbContext>();
        await masterDataContext.Skus.ExecuteDeleteAsync();
        await masterDataContext.ProductLines.ExecuteDeleteAsync();
        await masterDataContext.Owners.ExecuteDeleteAsync();
    }

    #region OrderConfirmedIntegrationEvent

    [Test]
    public async Task OrderConfirmedEvent_ZeroQuantityRequested_ThrowsExpected()
    {
        var sku = new Sku(EntityId.Create(), 1, "TESTSKU");

        await using var scope = _testFactory.Services.CreateAsyncScope();
        var inventoryDbContext = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        await inventoryDbContext.Skus.AddAsync(sku);
        await inventoryDbContext.SaveChangesAsync();

        // trigger a OrderLineAllocation.create() failure
        var orderId = Guid.NewGuid();
        var orderLine = new OrderLineEventModel(sku.Code, 0);
        var orderAllocatedEvent = new OrderConfirmedIntegrationEvent(
            1, orderId, AppDateTime.Now.Value, [orderLine], TestTokens.CallerId);

        var session = await _testFactory.Services.TrackActivity()
            .IncludeExternalTransports()
            .DoNotAssertOnExceptionsDetected()
            .SendMessageAndWaitAsync(orderAllocatedEvent);

        var message = session
            .MovedToErrorQueue
            .SingleMessage<OrderConfirmedIntegrationEvent>();

        Assert.That(message, Is.Not.Null);
        Assert.That(message.OrderId, Is.EqualTo(orderId));
    }

    [Test]
    public async Task OrderConfirmedEvent_InvalidSku_RequeuesMessage()
    {
        // dont setup any skus in Inventory
        var orderId = Guid.NewGuid();
        var orderConfirmedEvent = new OrderConfirmedIntegrationEvent(
            1, orderId, AppDateTime.Now.Value, [new OrderLineEventModel("TEST", 1)], TestTokens.CallerId);

        var session = await _testFactory.Services.TrackActivity()
            .IncludeExternalTransports()
            .DoNotAssertOnExceptionsDetected()
            .DoNotAssertOnTimeout()
            .Timeout(TimeSpan.FromSeconds(3))
            .SendMessageAndWaitAsync(orderConfirmedEvent);

        var requeuedEvent = session.Requeued.SingleMessage<OrderConfirmedIntegrationEvent>();

        Assert.Multiple(() =>
        {
            Assert.That(requeuedEvent.OrderId, Is.EqualTo(orderId));
            Assert.That(session.MovedToErrorQueue.AllMessages, Is.Empty);
        });
    }

    #endregion

    #region AllocatablePalletsIntegrationEvent

    [Test]
    public async Task AllocatablePalletsEvent_ZeroQuantityReceived_ThrowsExpected()
    {
        var sku = new Sku(EntityId.Create(), 1, "TESTSKU");

        await using var scope = _testFactory.Services.CreateAsyncScope();
        var inventoryDbContext = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        await inventoryDbContext.Skus.AddAsync(sku);
        await inventoryDbContext.SaveChangesAsync();

        // trigger a skureceipt.create() failure
        var receiptId = Guid.NewGuid();
        var palletsEvent = new AllocatablePalletsIntegrationEvent(
            1, receiptId, "R-TEST", DateTimeOffset.UtcNow.AddMinutes(-1),
            [new AllocatablePalletModel("TESTLPN", sku.Code, 0, "BULK-01")], TestTokens.CallerId);

        var session = await _testFactory.Services.TrackActivity()
            .DoNotAssertOnExceptionsDetected()
            .SendMessageAndWaitAsync(palletsEvent);

        var message = session
            .MovedToErrorQueue
            .SingleMessage<AllocatablePalletsIntegrationEvent>();

        Assert.That(message, Is.Not.Null);
        Assert.That(message.ReceiptId, Is.EqualTo(receiptId));
    }

    [Test]
    public async Task AllocatablePalletsEvent_InvalidSku_RequeuesMessage()
    {
        // dont setup any skus in Inventory
        var receiptId = Guid.NewGuid();
        var palletsEvent = new AllocatablePalletsIntegrationEvent(
            1, receiptId, "R-TEST", DateTimeOffset.UtcNow.AddMinutes(-1),
            [new AllocatablePalletModel("TESTLPN", "TESTSKU", 0, "BULK-01")], TestTokens.CallerId);

        var session = await _testFactory.Services.TrackActivity()
            .DoNotAssertOnExceptionsDetected()
            .DoNotAssertOnTimeout()
            .Timeout(TimeSpan.FromSeconds(3))
            .SendMessageAndWaitAsync(palletsEvent);

        var requeuedEvent = session.Requeued.SingleMessage<AllocatablePalletsIntegrationEvent>();

        Assert.Multiple(() =>
        {
            Assert.That(requeuedEvent.ReceiptId, Is.EqualTo(receiptId));
            Assert.That(session.MovedToErrorQueue.AllMessages, Is.Empty);
        });
    }

    #endregion

    #region SkuAddedIntegrationEvent

    [Test]
    public async Task SkuAddedEvent_SameSkuTwice_EachModuleRecordsItOnce()
    {
        var skuAdded = new SkuAddedIntegrationEvent(1, Guid.NewGuid(), "HF-20417", true, false, TestTokens.CallerId);
        await _testFactory.Services.TrackActivity().SendMessageAndWaitAsync(skuAdded);

        var session = await _testFactory.Services.TrackActivity().SendMessageAndWaitAsync(skuAdded);

        var inventorySkus = await GetInventorySkusAsync(skuAdded.OwnerId, skuAdded.Code);
        var receivingSkus = await GetReceivingSkusAsync(skuAdded.OwnerId, skuAdded.Code);

        Assert.Multiple(() =>
        {
            Assert.That(inventorySkus, Is.EqualTo(new[] { (skuAdded.SkuId, skuAdded.OwnerId, skuAdded.Code) }));
            Assert.That(receivingSkus, Is.EqualTo(new[]
            {
                (skuAdded.SkuId, skuAdded.OwnerId, skuAdded.Code, skuAdded.IsLotTracked, skuAdded.IsExpirationTracked)
            }));
            Assert.That(session.Discarded.RecordsInOrder().Select(r => r.Envelope?.Destination),
                Is.EquivalentTo(new[] { InventorySkuAddedQueue, ReceivingSkuAddedQueue }));
            Assert.That(session.MovedToErrorQueue.AllMessages(), Is.Empty);
        });
    }

    [Test]
    public async Task SkuAddedEvent_InventoryHandlesSameSkuConcurrently_RecordsItOnce()
    {
        var skuAdded = new SkuAddedIntegrationEvent(1, Guid.NewGuid(), "HF-20417", true, false, TestTokens.CallerId);

        var handlings = HandleTwiceAtOnce(services => new InventorySkuAddedHandler().Handle(
            skuAdded,
            services.GetRequiredService<SubscriberDbContext>(),
            NullLogger<InventorySkuAddedHandler>.Instance,
            CancellationToken.None));

        Assert.ThrowsAsync<InventorySkuExistsException>(() => Task.WhenAll(handlings));

        var recorded = await GetInventorySkusAsync(skuAdded.OwnerId, skuAdded.Code);

        Assert.Multiple(() =>
        {
            Assert.That(recorded, Is.EqualTo(new[] { (skuAdded.SkuId, skuAdded.OwnerId, skuAdded.Code) }));
            Assert.That(handlings.Select(h => h.Exception?.InnerException?.GetType()),
                Is.EquivalentTo(new[] { null, typeof(InventorySkuExistsException) }));
        });
    }

    [Test]
    public async Task SkuAddedEvent_ReceivingHandlesSameSkuConcurrently_RecordsItOnce()
    {
        var skuAdded = new SkuAddedIntegrationEvent(1, Guid.NewGuid(), "HF-20417", true, false, TestTokens.CallerId);

        var handlings = HandleTwiceAtOnce(services => new ReceivingSkuAddedHandler().Handle(
            skuAdded,
            services.GetRequiredService<EventSubscriberDbContext>(),
            NullLogger<ReceivingSkuAddedHandler>.Instance,
            CancellationToken.None));

        Assert.ThrowsAsync<ReceivingSkuExistsException>(() => Task.WhenAll(handlings));

        var recorded = await GetReceivingSkusAsync(skuAdded.OwnerId, skuAdded.Code);

        Assert.Multiple(() =>
        {
            Assert.That(recorded, Is.EqualTo(new[]
            {
                (skuAdded.SkuId, skuAdded.OwnerId, skuAdded.Code, skuAdded.IsLotTracked, skuAdded.IsExpirationTracked)
            }));
            Assert.That(handlings.Select(h => h.Exception?.InnerException?.GetType()),
                Is.EquivalentTo(new[] { null, typeof(ReceivingSkuExistsException) }));
        });
    }

    #endregion


    #region Helpers

    private async Task PostDeliveryReceipt(
        ReceiveDeliveryCommand command, int ownerId)
    {
        using var request = CreateRequest(
            HttpMethod.Post,
            $"{ReceivingExtensions.ReceivingRoute}/receipts",
            ownerId,
            ThroughlineRoles.Receiving,
            ThroughlineRoles.OwnerRole(ownerId));

        request.Content = JsonContent.Create(command);

        await _client.SendAsync(request);
    }


    private async Task SeedMasterDataProductLine(int ownerId, string productLine)
    {
        await using var scope = _testFactory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<MasterDataDbContext>();

        await dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO master_data.owners (id, name, allocation_policy) VALUES ({ownerId}, 'Test Owner', 'Fifo');
             INSERT INTO master_data.product_lines (owner_id, code, name) VALUES ({ownerId}, {productLine}, 'Test');
             """);
    }

    private async Task PostSku(int ownerId, string code, string productLine)
    {
        using var request = CreateRequest(
            HttpMethod.Post,
            $"{MasterDataExtensions.MasterDataRoute}/skus",
            ownerId,
            ThroughlineRoles.Receiving,
            ThroughlineRoles.OwnerRole(ownerId));

        request.Content = JsonContent.Create(new
        {
            code,
            productLine,
            isLotTracked = false,
            isExpirationTracked = false,
            cartonQuantity = 12,
            palletQuantity = 480
        });

        using var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }

    private static CreateOrderCommand TestCreateOrderCommand() =>
        new(
            "Test PO",
            "testreference",
            "test address",
            null,
            "TestCity",
            "OR",
            "97211", [
                new CreateOrderCommandItem("TESTSKU", 1)
            ]);

    private async Task SeedInventorySkus(CreateOrderCommand command, int ownerId)
    {
        await using var scope = _testFactory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        await dbContext.Skus.AddAsync(new Sku(EntityId.Create(), ownerId, command.Items.Single().Sku));
        await dbContext.SaveChangesAsync();
    }

    // Ordering's row and Inventory's copy of the order both record who submitted it
    private async Task AssertOrderCreatedByCaller(Guid orderId)
    {
        await using var scope = _testFactory.Services.CreateAsyncScope();
        var orderingOrder = await scope.ServiceProvider.GetRequiredService<OrderingOrdersDbContext>().Orders
            .SingleAsync(o => o.OrderId == orderId);
        var inventoryOrder = await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Orders
            .SingleAsync(o => o.Id == orderId);

        Assert.Multiple(() =>
        {
            Assert.That(orderingOrder.CreatedBy, Is.EqualTo(TestTokens.CallerId));
            Assert.That(inventoryOrder.CreatedBy, Is.EqualTo(TestTokens.CallerId));
        });
    }

    private async Task<OrderAllocationModel?> GetInventoryOrder(Guid orderId, int ownerId)
    {
        using var request = CreateRequest(
            HttpMethod.Get, InventoryTests.GetAllocatedOrderRoute(orderId), ownerId,
            ThroughlineRoles.OwnerRole(ownerId), ThroughlineRoles.OutboundPlanning);

        using var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<OrderAllocationModel>();
    }

    // Fires the handling twice "at once": each parks on the gate, then both are released together. The handler is
    // called directly, on its own scope and DbContext, because the queue may run two copies one at a time. Called
    // directly, the losing copy's exception reaches the test instead of Wolverine's discard.
    private Task[] HandleTwiceAtOnce(Func<IServiceProvider, Task> handle)
    {
        var gate = new TaskCompletionSource();
        var handlings = Enumerable.Range(0, 2)
            .Select(async _ =>
            {
                await gate.Task;
                await using var scope = _testFactory.Services.CreateAsyncScope();
                await handle(scope.ServiceProvider);
            })
            .ToArray();
        gate.SetResult();

        return handlings;
    }

    private async Task<IReadOnlyList<(Guid SkuId, int OwnerId, string Code)>> GetInventorySkusAsync(
        int ownerId, string code)
    {
        await using var scope = _testFactory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        var skus = await dbContext.Skus.AsNoTracking()
            .Where(s => s.OwnerId == ownerId && s.Code == code)
            .ToListAsync();

        return skus.Select(s => (s.Id.Value, s.OwnerId, s.Code)).ToList();
    }

    private async Task<IReadOnlyList<(Guid SkuId, int OwnerId, string SkuCode, bool IsLotTracked,
        bool IsExpirationTracked)>> GetReceivingSkusAsync(int ownerId, string skuCode)
    {
        await using var scope = _testFactory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ReceivingDbContext>();

        var skus = await dbContext.Skus.AsNoTracking()
            .Where(s => s.OwnerId == ownerId && s.SkuCode == skuCode)
            .ToListAsync();

        return skus.Select(s => (s.SkuId, s.OwnerId, s.SkuCode, s.IsLotTracked, s.IsExpirationTracked)).ToList();
    }

    #endregion
}