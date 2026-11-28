using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Throughline.Api.Tests.Common;
using Throughline.Api.Tests.Common.Auth;
using Throughline.Common.Presentation.Auth;
using Throughline.Modules.Inventory.Infrastructure.Db;
using Throughline.Modules.MasterData.Application.AddSku;
using Throughline.Modules.MasterData.Application.Models;
using Throughline.Modules.MasterData.Contracts.Events;
using Throughline.Modules.MasterData.Infrastructure.Db;
using Throughline.Modules.MasterData.Presentation;
using Throughline.Modules.Receiving.Infrastructure.Db;
using Wolverine.Tracking;
using OrderingOrdersDbContext = Throughline.Modules.Ordering.Infrastructure.Orders.OrdersDbContext;

namespace Throughline.Api.Tests.MasterData;

[Category("Integration")]
internal sealed class MasterDataTests : IntegrationTestsBase
{
    private const string OwnersUri = MasterDataExtensions.MasterDataRoute + "/owners";
    private const string ProductLinesUri = MasterDataExtensions.MasterDataRoute + "/product-lines";
    private const string SkusUri = MasterDataExtensions.MasterDataRoute + "/skus";

    // Master data's changelog checks other modules' tables before one of its changes, so their schemas come first
    protected override async Task MigrateAsync()
    {
        await _testFactory.MigrateAsync<OrderingOrdersDbContext>();
        await _testFactory.MigrateAsync<InventoryDbContext>();
        await _testFactory.MigrateAsync<ReceivingDbContext>();
        await _testFactory.MigrateAsync<MasterDataDbContext>();
    }

    [SetUp]
    public async Task SetUp()
    {
        await ExecuteAsync(
            """
            INSERT INTO master_data.owners (id, name, allocation_policy) VALUES
                (1, 'Harrow & Finch Outfitters', 'Fifo'),
                (2, 'Kestrel', 'Fifo'),
                (3, 'Brightwell', 'Fifo');
            INSERT INTO master_data.product_lines (owner_id, code, name) VALUES
                (1, 'OUTERWEAR', 'Outerwear'),
                (1, 'FOOTWEAR', 'Footwear'),
                (2, 'OUTERWEAR', 'Kestrel Outerwear');
            """);
    }

    [TearDown]
    public async Task TearDown()
    {
        await ExecuteAsync(
            """
            DELETE FROM master_data.skus;
            DELETE FROM master_data.product_lines;
            DELETE FROM master_data.owners;
            """);
    }

    [Test]
    public async Task GetOwners_CallerHoldsSomeOwnerRoles_ReturnsThoseOwnersSortedByName()
    {
        using var request = CreateRequestWithoutOwner(HttpMethod.Get, OwnersUri,
            ThroughlineRoles.Receiving, ThroughlineRoles.OwnerRole(2), ThroughlineRoles.OwnerRole(3),
            ThroughlineRoles.OwnerRole(99));

        var response = await _client.SendAsync(request);
        var list = await response.Content.ReadFromJsonAsync<OwnerListModel>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(list?.Owners, Is.EqualTo(new[] { new OwnerModel(3, "Brightwell"), new OwnerModel(2, "Kestrel") }));
        });
    }

    [Test]
    public async Task GetOwners_NeitherReceivingNorApplicationSupport_ReturnsForbidden()
    {
        using var request = CreateRequestWithoutOwner(HttpMethod.Get, OwnersUri,
            ThroughlineRoles.OutboundPlanning, ThroughlineRoles.OwnerRole(1));

        var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task GetProductLines_OwnerRoleHeld_ReturnsOwnersProductLinesSortedByName()
    {
        using var request = CreateRequest(HttpMethod.Get, ProductLinesUri, 1,
            ThroughlineRoles.ApplicationSupport, ThroughlineRoles.OwnerRole(1));

        var response = await _client.SendAsync(request);
        var list = await response.Content.ReadFromJsonAsync<ProductLineListModel>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(list?.OwnerId, Is.EqualTo(1));
            Assert.That(list?.ProductLines, Is.EqualTo(new[]
            {
                new ProductLineModel("FOOTWEAR", "Footwear"),
                new ProductLineModel("OUTERWEAR", "Outerwear")
            }));
        });
    }

    [Test]
    public async Task GetProductLines_NotInOwnerRole_ReturnsForbidden()
    {
        using var request = CreateRequest(HttpMethod.Get, ProductLinesUri, 1,
            ThroughlineRoles.Receiving, ThroughlineRoles.OwnerRole(2));

        var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task PostSku_Valid_StoresSkuAndAnnouncesIt()
    {
        HttpResponseMessage? response = null;

        var session = await _testFactory.Services.ExecuteAndWaitAsync(async _ =>
        {
            response = await PostSkuAsync(1, ValidSku(" hf-20417 ", " outerwear "));
        });

        Assert.That(response, Is.Not.Null);
        var result = await response.Content.ReadFromJsonAsync<AddSkuResult>();
        var stored = await GetSkuAsync(1, "HF-20417");
        var announced = session.FindSingleTrackedMessageOfType<SkuAddedIntegrationEvent>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(response.Headers.Location, Is.Null);
            Assert.That(result, Is.EqualTo(new AddSkuResult(1, "HF-20417")));
            Assert.That(stored?.ProductLine, Is.EqualTo("OUTERWEAR"));
            Assert.That(stored?.CartonQuantity, Is.EqualTo(12));
            Assert.That(stored?.PalletQuantity, Is.EqualTo(480));
            Assert.That(stored?.CreatedBy, Is.EqualTo(TestTokens.CallerId));
            Assert.That(stored?.CreatedOn, Is.Not.Null);
            Assert.That(announced, Is.EqualTo(new SkuAddedIntegrationEvent(
                1, stored?.SkuId ?? Guid.Empty, "HF-20417", true, false, TestTokens.CallerId)));
        });
    }

    [Test]
    public async Task PostSku_OwnerHasCodeInAnotherCase_ReturnsConflictAndAddsNothing()
    {
        await PostSkuAsync(1, ValidSku("HF-20417", "OUTERWEAR"));

        var response = await PostSkuAsync(1, ValidSku(" hf-20417", "FOOTWEAR"));
        var details = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        var count = await CountSkusAsync(1);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(details?.Errors.Keys, Is.EqualTo(new[] { AddSkuCommand.CodeField }));
            Assert.That(count, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task PostSku_AnotherOwnerHasCode_AddsIt()
    {
        await PostSkuAsync(2, ValidSku("HF-20417", "OUTERWEAR"));

        var response = await PostSkuAsync(1, ValidSku("HF-20417", "OUTERWEAR"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    [Test]
    public async Task PostSku_ProductLineOnlyAnotherOwnersHas_ReturnsBadRequestOnProductLine()
    {
        await ExecuteAsync("INSERT INTO master_data.product_lines (owner_id, code, name) VALUES (2, 'TOYS', 'Toys')");

        var response = await PostSkuAsync(1, ValidSku("HF-20417", "TOYS"));
        var details = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        var count = await CountSkusAsync(1);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(details?.Errors.Keys, Is.EqualTo(new[] { AddSkuCommand.ProductLineField }));
            Assert.That(count, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task PostSku_FieldLeftOut_ReturnsRequiredErrorNamedForTheProperty()
    {
        var sku = new { code = "HF-20417", productLine = "OUTERWEAR", isLotTracked = true, cartonQuantity = 12, palletQuantity = 480 };

        var response = await PostSkuAsync(1, sku);
        var details = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(details?.Errors, Is.EquivalentTo(new Dictionary<string, string[]>
            {
                ["isExpirationTracked"] = ["isExpirationTracked is required."]
            }));
        });
    }

    [Test]
    public async Task PostSku_NeitherReceivingNorApplicationSupport_ReturnsForbiddenAndAddsNothing()
    {
        using var request = CreateRequest(HttpMethod.Post, SkusUri, 1,
            ThroughlineRoles.OutboundPlanning, ThroughlineRoles.OwnerRole(1));
        request.Content = JsonContent.Create(ValidSku("HF-20417", "OUTERWEAR"));

        var response = await _client.SendAsync(request);
        var count = await CountSkusAsync(1);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(count, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task SkuReader_ChangelogApplied_KeepsReadAccessToSkus()
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = new NpgsqlCommand(
            "SELECT has_table_privilege('sku_reader', 'master_data.skus', 'SELECT')", connection);

        var canRead = await command.ExecuteScalarAsync();

        Assert.That(canRead, Is.True);
    }

    private static object ValidSku(string code, string productLine) =>
        new
        {
            code,
            productLine,
            isLotTracked = true,
            isExpirationTracked = false,
            cartonQuantity = 12,
            palletQuantity = 480
        };

    private async Task<HttpResponseMessage> PostSkuAsync(int ownerId, object sku)
    {
        using var request = CreateRequest(HttpMethod.Post, SkusUri, ownerId,
            ThroughlineRoles.Receiving, ThroughlineRoles.OwnerRole(ownerId));
        request.Content = JsonContent.Create(sku);

        return await _client.SendAsync(request);
    }

    /// <summary>
    ///     Builds a request that names no owner, for an endpoint that isn't owner-scoped
    /// </summary>
    private static HttpRequestMessage CreateRequestWithoutOwner(HttpMethod method, string uri, params string[] roles)
    {
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(roles));

        return request;
    }

    private async Task<StoredSku?> GetSkuAsync(int ownerId, string code)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT sku_id, product_line, carton_quantity, pallet_quantity, created_by, created_on
            FROM master_data.skus WHERE owner_id = @ownerId AND code = @code
            """, connection);
        command.Parameters.AddWithValue("ownerId", ownerId);
        command.Parameters.AddWithValue("code", code);

        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync()
            ? new StoredSku(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                await reader.IsDBNullAsync(4) ? null : reader.GetGuid(4),
                await reader.IsDBNullAsync(5) ? null : reader.GetFieldValue<DateTimeOffset>(5))
            : null;
    }

    private async Task<long> CountSkusAsync(int ownerId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM master_data.skus WHERE owner_id = @ownerId", connection);
        command.Parameters.AddWithValue("ownerId", ownerId);

        return (long)(await command.ExecuteScalarAsync() ?? 0L);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<NpgsqlConnection> OpenConnectionAsync()
    {
        var connectionString = _testFactory.Services.GetRequiredService<IConfiguration>()
                                   .GetConnectionString("Throughline")
                               ?? throw new InvalidOperationException("No Throughline connection string.");

        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        return connection;
    }

    private sealed record StoredSku(
        Guid SkuId,
        string ProductLine,
        int CartonQuantity,
        int PalletQuantity,
        Guid? CreatedBy,
        DateTimeOffset? CreatedOn);
}
