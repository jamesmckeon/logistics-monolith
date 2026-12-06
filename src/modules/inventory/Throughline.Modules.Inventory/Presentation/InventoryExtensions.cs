using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Throughline.Common.Infrastructure;
using Throughline.Common.Presentation;
using Throughline.Common.Presentation.Auth;
using Throughline.Common.Presentation.Http;
using Throughline.Modules.Inventory.Application.AllocateOrders;
using Throughline.Modules.Inventory.Application.Queries;
using Throughline.Modules.Inventory.Auth;
using Throughline.Modules.Inventory.Domain.Allocation;
using Throughline.Modules.Inventory.Domain.Inventory;
using Throughline.Modules.Inventory.Domain.Owners;
using Throughline.Modules.Inventory.Infrastructure.Common;
using Throughline.Modules.Inventory.Infrastructure.Db;
using Throughline.Modules.Inventory.Infrastructure.Events;
using Throughline.Modules.Ordering.Contracts.Events;
using Wolverine;
using Wolverine.AzureServiceBus;
using Wolverine.ErrorHandling;

namespace Throughline.Modules.Inventory.Presentation;

public static class InventoryExtensions
{
    public const string InventoryRoute = "/inventory";

    public static IServiceCollection AddInventory(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<InventoryDbContext>(configuration, InfrastructureSettings.SchemaName);
        services.AddModuleDbContext<SubscriberDbContext>(configuration, InfrastructureSettings.SchemaName);

        services.ConfigureWolverine(opts =>
        {
            opts.Discovery.IncludeAssembly(typeof(InventoryExtensions).Assembly);
            // a duplicate sku written by a received integration event is "ok", i.e., not an error that needs
            // to bubble up
            opts.OnException<SkuExistsException>().Discard();
            opts.ListenToAzureServiceBusSubscription("inventory")
                .FromTopic(OrderConfirmedIntegrationEvent.TopicName)
                .UseDurableInbox();
        });

        // Forward each interface the context implements to the same scoped instance.
        // AddScoped<TInterface, InventoryDbContext>() would build a separate context per
        // interface, so repositories and the unit of work would track changes in different contexts.
        services.AddScoped<IOrderAllocationRepository>(sp => sp.GetRequiredService<InventoryDbContext>());
        services.AddScoped<IInventoryRepository>(sp => sp.GetRequiredService<InventoryDbContext>());
        services.AddScoped<IOwnerProvider>(sp => sp.GetRequiredService<InventoryDbContext>());

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAllocationService, AllocationService>();
        services.AddScoped<IOrderAllocationService, OrderAllocationService>();
        services.AddScoped<AllocateOrdersHandler>();
        services.AddScoped<GetOrderQuery>();
        services.AddScoped<GetAllocationWorklistQuery>();

        // allocation is outbound planning work, though its stock rules live in Inventory
        services.AddAuthorizationBuilder()
            .AddPolicy(InventoryPolicies.AllocateOrders, p =>
                p.RequireRole(ThroughlineRoles.OutboundPlanning))
            .AddPolicy(InventoryPolicies.ReadAllocatedOrder, p =>
                p.RequireRole(ThroughlineRoles.OutboundPlanning));

        return services;
    }

    /// <summary>
    ///     Adds OwnerId to the request span and logging scope
    /// </summary>
    private static IDisposable? OwnerScope(ILoggerFactory loggerFactory, int ownerId)
    {
        // owner attribution on the per-request span the ASP.NET Core instrumentation already emits
        Activity.Current?.SetTag("owner_id", ownerId);

        // owner on every log record in the request
        return loggerFactory.CreateLogger("Inventory").BeginScope("Owner {OwnerId}", ownerId);
    }

    private static async Task<IResult> GetWorklistAsync(
        AllocationWorklist worklist,
        int? batchSize,
        RequestContext requestContext,
        ILoggerFactory loggerFactory,
        GetAllocationWorklistQuery query,
        CancellationToken token)
    {
        using var _ = OwnerScope(loggerFactory, requestContext.OwnerId);
        var result = await query.GetWorklistAsync(requestContext.OwnerId, worklist, batchSize, token);

        return result.Succeeded ? Results.Ok(result.Value) : result.ToFailureResponse();
    }

    public static IEndpointRouteBuilder MapInventory(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(InventoryRoute).WithTags("Inventory");

        group.MapGet("/orders/{orderId}", async (
            Guid orderId,
            RequestContext requestContext,
            ILoggerFactory loggerFactory,
            GetOrderQuery query,
            CancellationToken token) =>
        {
            using var _ = OwnerScope(loggerFactory, requestContext.OwnerId);

            return await query.GetOrderByIdAsync(requestContext.OwnerId, orderId, token) is { } order
                ? Results.Ok(order)
                : Results.NotFound();
        }).RequireAuthorization(InventoryPolicies.ReadAllocatedOrder);

        // The allocation worklists; each may be truncated to the batch size, so allocate and fetch again for more
        group.MapGet("/orders/unreleased", (
                int? batchSize,
                RequestContext requestContext,
                ILoggerFactory loggerFactory,
                GetAllocationWorklistQuery query,
                CancellationToken token) =>
            GetWorklistAsync(AllocationWorklist.Unreleased, batchSize, requestContext, loggerFactory, query, token))
            .RequireAuthorization(InventoryPolicies.ReadAllocatedOrder);

        group.MapGet("/orders/backordered", (
                int? batchSize,
                RequestContext requestContext,
                ILoggerFactory loggerFactory,
                GetAllocationWorklistQuery query,
                CancellationToken token) =>
            GetWorklistAsync(AllocationWorklist.Backordered, batchSize, requestContext, loggerFactory, query, token))
            .RequireAuthorization(InventoryPolicies.ReadAllocatedOrder);


        group.MapPost("/orders/allocate", async Task<IResult> (
            AllocateOrdersCommand command,
            AllocateOrdersHandler handler,
            RequestContext requestContext,
            ILoggerFactory loggerFactory,
            CancellationToken token) =>
        {
            using var _ = OwnerScope(loggerFactory, requestContext.OwnerId);
            var result = await handler.AllocateOrdersAsync(requestContext.OwnerId, requestContext.CallerId, command, token);

            if (result.IsBadRequest)
            {
                return TypedResults.BadRequest(result.Errors);
            }

            return TypedResults.Ok(result);
        }).RequireAuthorization(InventoryPolicies.AllocateOrders);

        return app;
    }
}