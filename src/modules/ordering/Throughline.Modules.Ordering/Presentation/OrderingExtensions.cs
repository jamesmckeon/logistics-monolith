using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Throughline.Common.Infrastructure;
using Throughline.Common.Presentation;
using Throughline.Common.Presentation.Auth;
using Throughline.Common.Presentation.Http;
using Throughline.Modules.Ordering.Application.CreateOrder;
using Throughline.Modules.Ordering.Application.Models;
using Throughline.Modules.Ordering.Application.Queries;
using Throughline.Modules.Ordering.Auth;
using Throughline.Modules.Ordering.Contracts.Events;
using Throughline.Modules.Ordering.Infrastructure.Orders;
using Wolverine;
using Wolverine.AzureServiceBus;

namespace Throughline.Modules.Ordering.Presentation;

public static class OrderingExtensions
{
    public const string OrdersRoute = "/orders";

    public static IServiceCollection AddOrdering(this IServiceCollection services, IConfiguration config)
    {
        services.AddModuleDbContext<OrdersDbContext>(config, OrdersDbContext.SchemaName);

        services.AddScoped<IOrdersRepository, OrdersRepository>();
        services.AddScoped<CreateOrderHandler>();
        services.AddScoped<GetOrderByIdQuery>();

        services.AddAuthorizationBuilder()
            .AddPolicy(OrderingPolicies.CreateOrder, p => p.RequireRole(ThroughlineRoles.OrderIntakeIntegrator))
            .AddPolicy(OrderingPolicies.ReadOrder, p => p.RequireRole(ThroughlineRoles.OrderIntakeIntegrator));

        services.ConfigureWolverine(opts =>
        {
            opts.PublishMessage<OrderConfirmedIntegrationEvent>()
                .ToAzureServiceBusTopic(OrderConfirmedIntegrationEvent.TopicName)
                .UseDurableOutbox();
        });

        return services;
    }

    /// <summary>
    ///     Adds OwnerId to the request header and logging scope
    /// </summary>
    private static IDisposable? OwnerScope(ILoggerFactory loggerFactory, int ownerId)
    {
        // owner attribution on the per-request span (the one record the ASP.NET Core
        // instrumentation already emits with method/route/status/duration).
        Activity.Current?.SetTag("owner_id", ownerId);

        // owner on every log record in the request
        return loggerFactory.CreateLogger("Ordering.Intake").BeginScope("Owner {OwnerId}", ownerId);
    }

    public static IEndpointRouteBuilder MapOrdering(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(OrdersRoute).WithTags("Ordering");

        group.MapPost("/", async (
            CreateOrderCommand command,
            CreateOrderHandler handler,
            RequestContext requestContext,
            ILoggerFactory loggerFactory,
            CancellationToken token) =>
        {
            using var _ = OwnerScope(loggerFactory, requestContext.OwnerId);
            var result = await handler.CreateOrderAsync(requestContext.OwnerId, requestContext.CallerId, command, token);

            if (!result.Succeeded)
            {
                return result.ToFailureResponse();
            }

            var uri = $"{OrdersRoute}/{result.Value.OrderId}";
            var response = CreateOrderResponse.FromResult(result.Value);

            return result.Value.Created ? TypedResults.Created(uri, response) : TypedResults.Ok(response);
        }).RequireAuthorization(OrderingPolicies.CreateOrder);

        group.MapGet("/{orderId}", async Task<Results<Ok<OrderModel>, NotFound>> (
            CancellationToken token,
            Guid orderId,
            RequestContext requestContext,
            ILoggerFactory loggerFactory,
            GetOrderByIdQuery query) =>
        {
            using var _ = OwnerScope(loggerFactory, requestContext.OwnerId);
            var model = await query.GetOrderByIdAsync(orderId, requestContext.OwnerId, token);

            if (model is null)
            {
                return TypedResults.NotFound();
            }

            return TypedResults.Ok(model);
        }).RequireAuthorization(OrderingPolicies.ReadOrder);


        return app;
    }
}