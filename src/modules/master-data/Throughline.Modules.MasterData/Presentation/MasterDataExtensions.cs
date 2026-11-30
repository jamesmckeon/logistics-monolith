using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Throughline.Common.Infrastructure;
using Throughline.Common.Infrastructure.Logging;
using Throughline.Common.Presentation;
using Throughline.Common.Presentation.Auth;
using Throughline.Common.Presentation.Http;
using Throughline.Modules.MasterData.Application.AddSku;
using Throughline.Modules.MasterData.Application.Models;
using Throughline.Modules.MasterData.Application.Queries;
using Throughline.Modules.MasterData.Auth;
using Throughline.Modules.MasterData.Domain.ProductLines;
using Throughline.Modules.MasterData.Domain.Skus;
using Throughline.Modules.MasterData.Infrastructure.Common;
using Throughline.Modules.MasterData.Infrastructure.Db;

namespace Throughline.Modules.MasterData.Presentation;

public static class MasterDataExtensions
{
    public const string MasterDataRoute = "/master-data";

    public static IServiceCollection AddMasterData(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<MasterDataDbContext>(configuration, InfrastructureSettings.SchemaName);

        // Forward each interface the context implements to the same scoped instance, so they share one change tracker
        services.AddScoped<ISkuRepository>(sp => sp.GetRequiredService<MasterDataDbContext>());
        services.AddScoped<IProductLineProvider>(sp => sp.GetRequiredService<MasterDataDbContext>());

        services.AddScoped<AddSkuHandler>();
        services.AddScoped<GetOwnersQuery>();
        services.AddScoped<GetProductLinesQuery>();

        // Receiving operators and support engineers add SKUs. The owner list names no owner: it lists the owners
        // whose roles the caller holds, so it isn't owner-scoped.
        services.AddAuthorizationBuilder()
            .AddPolicy(MasterDataPolicies.ReadOwners, p => p
                .RequireRole(ThroughlineRoles.Receiving, ThroughlineRoles.ApplicationSupport)
                .AddRequirements(new NotOwnerScopedRequirement()))
            .AddPolicy(MasterDataPolicies.ReadProductLines, p =>
                p.RequireRole(ThroughlineRoles.Receiving, ThroughlineRoles.ApplicationSupport))
            .AddPolicy(MasterDataPolicies.AddSku, p =>
                p.RequireRole(ThroughlineRoles.Receiving, ThroughlineRoles.ApplicationSupport));

        return services;
    }

    public static IEndpointRouteBuilder MapMasterData(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(MasterDataRoute).WithTags("MasterData");

        group.MapGet("/owners", async Task<IResult> (
                ClaimsPrincipal user,
                GetOwnersQuery query,
                CancellationToken token) =>
            {
                var result = await query.GetOwnersAsync(
                    ownerId => user.IsInRole(ThroughlineRoles.OwnerRole(ownerId)), token);

                return result.Succeeded ? TypedResults.Ok(result.Value) : result.ToFailureResponse();
            })
            .RequireAuthorization(MasterDataPolicies.ReadOwners)
            .Produces<OwnerListModel>();

        group.MapGet("/product-lines", async Task<IResult> (
                RequestContext requestContext,
                ILoggerFactory loggerFactory,
                GetProductLinesQuery query,
                CancellationToken token) =>
            {
                using var _ = LoggerScopeFactory.OwnerScope(
                    loggerFactory.CreateLogger("MasterData"), requestContext.OwnerId);

                var result = await query.GetProductLinesAsync(requestContext.OwnerId, token);

                return result.Succeeded ? TypedResults.Ok(result.Value) : result.ToFailureResponse();
            })
            .RequireAuthorization(MasterDataPolicies.ReadProductLines)
            .Produces<ProductLineListModel>();

        // No Location header: there's no route that reads a SKU
        group.MapPost("/skus", async Task<IResult> (
                AddSkuCommand command,
                RequestContext requestContext,
                ILoggerFactory loggerFactory,
                AddSkuHandler handler,
                CancellationToken token) =>
            {
                using var _ = LoggerScopeFactory.OwnerScope(
                    loggerFactory.CreateLogger("MasterData"), requestContext.OwnerId);

                var result = await handler.AddSkuAsync(
                    requestContext.OwnerId, requestContext.CallerId, command, token);

                return result.Succeeded
                    ? TypedResults.Created((string?)null, result.Value)
                    : result.ToFailureResponse();
            })
            .RequireAuthorization(MasterDataPolicies.AddSku)
            .Produces<AddSkuResult>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesValidationProblem(StatusCodes.Status409Conflict);

        return app;
    }
}
