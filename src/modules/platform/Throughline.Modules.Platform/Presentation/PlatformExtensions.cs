using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Throughline.Common.Infrastructure;
using Throughline.Common.Presentation;
using Throughline.Common.Presentation.Auth;
using Throughline.Common.Presentation.Http;
using Throughline.Modules.Platform.Application.Common;
using Throughline.Modules.Platform.Application.DeadLetters;
using Throughline.Modules.Platform.Application.Models;
using Throughline.Modules.Platform.Application.Queries;
using Throughline.Modules.Platform.Auth;
using Throughline.Modules.Platform.Infrastructure.Common;
using Throughline.Modules.Platform.Infrastructure.Db;

namespace Throughline.Modules.Platform.Presentation;

public static class PlatformExtensions
{
    public const string PlatformRoute = "/platform";

    public static IServiceCollection AddPlatform(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<PlatformDbContext>(configuration, InfrastructureSettings.SchemaName);
        services.AddScoped<IDeadLetterStore>(sp => sp.GetRequiredService<PlatformDbContext>());
        services.AddScoped<GetDeadLettersQuery>();
        services.AddScoped<GetDiscardsQuery>();
        services.AddScoped<ReplayDeadLettersHandler>();
        services.AddScoped<DiscardDeadLettersHandler>();

        // Dead letters hold every owner's messages, so Platform's policies aren't owner-scoped
        services.AddAuthorizationBuilder()
            .AddPolicy(PlatformPolicies.ReadDeadLetters, p => p
                .RequireRole(ThroughlineRoles.ApplicationSupport)
                .AddRequirements(new NotOwnerScopedRequirement()))
            .AddPolicy(PlatformPolicies.ReplayDeadLetters, p => p
                .RequireRole(ThroughlineRoles.ApplicationSupport)
                .AddRequirements(new NotOwnerScopedRequirement()))
            .AddPolicy(PlatformPolicies.DiscardDeadLetters, p => p
                .RequireRole(ThroughlineRoles.ApplicationSupport)
                .AddRequirements(new NotOwnerScopedRequirement()))
            .AddPolicy(PlatformPolicies.ReadDeadLetterDiscards, p => p
                .RequireRole(ThroughlineRoles.ApplicationSupport)
                .AddRequirements(new NotOwnerScopedRequirement()));

        return services;
    }

    public static IEndpointRouteBuilder MapPlatform(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(PlatformRoute).WithTags("Platform");

        group.MapGet("/dead-letters", async Task<IResult> (
            int? ownerId,
            string? exceptionMessage,
            GetDeadLettersQuery query,
            CancellationToken token) =>
        {
            var result = await query.GetDeadLettersAsync(ownerId, exceptionMessage, token);

            return result.Succeeded ? TypedResults.Ok(result.Value) : result.ToFailureResponse();
        }).RequireAuthorization(PlatformPolicies.ReadDeadLetters);

        group.MapGet("/dead-letters/{deadLetterId:guid}", async Task<IResult> (
            Guid deadLetterId,
            GetDeadLettersQuery query,
            CancellationToken token) =>
        {
            var result = await query.GetDeadLetterAsync(deadLetterId, token);

            return result.Succeeded ? TypedResults.Ok(result.Value) : result.ToFailureResponse();
        }).RequireAuthorization(PlatformPolicies.ReadDeadLetters);

        // No body and no Location: the replay happens when Wolverine next moves the marked dead letters back
        group.MapPost("/dead-letters/replays", async Task<IResult> (
                ReplayDeadLettersCommand command,
                RequestContext requestContext,
                ReplayDeadLettersHandler handler,
                CancellationToken token) =>
            {
                var result = await handler.ReplayDeadLettersAsync(requestContext.CallerId, command, token);

                return result.Succeeded ? TypedResults.Accepted((string?)null) : result.ToFailureResponse();
            })
            .RequireAuthorization(PlatformPolicies.ReplayDeadLetters)
            .Produces(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        // No Location: the discards are looked up by dead-letter ID, through the discard lookup
        group.MapPost("/dead-letters/discards", async Task<IResult> (
                DiscardDeadLettersCommand command,
                RequestContext requestContext,
                DiscardDeadLettersHandler handler,
                CancellationToken token) =>
            {
                var result = await handler.DiscardDeadLettersAsync(requestContext.CallerId, command, token);

                return result.Succeeded ? TypedResults.Created((string?)null, result.Value) : result.ToFailureResponse();
            })
            .RequireAuthorization(PlatformPolicies.DiscardDeadLetters)
            .Produces<ListModel<DiscardedDeadLetterModel>>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/dead-letters/discards", async Task<IResult> (
                int? ownerId,
                GetDiscardsQuery query,
                CancellationToken token) =>
            {
                var result = await query.GetDiscardsAsync(ownerId, token);

                return result.Succeeded ? TypedResults.Ok(result.Value) : result.ToFailureResponse();
            })
            .RequireAuthorization(PlatformPolicies.ReadDeadLetterDiscards)
            .Produces<ListModel<DiscardModel>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/dead-letters/discards/{deadLetterId:guid}", async Task<IResult> (
                Guid deadLetterId,
                GetDiscardsQuery query,
                CancellationToken token) =>
            {
                var result = await query.GetDiscardAsync(deadLetterId, token);

                return result.Succeeded ? TypedResults.Ok(result.Value) : result.ToFailureResponse();
            })
            .RequireAuthorization(PlatformPolicies.ReadDeadLetterDiscards)
            .Produces<DiscardModel>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
