using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Npgsql;

namespace Throughline.Api.Health;

internal static class HealthCheckExtensions
{
    public const string ReadinessRoute = "/health";
    public const string LivenessRoute = "/alive";

    private const string PostgresCheckName = "postgres";

    // A probe needs its answer sooner than the connect and command timeouts requests run with. The
    // check's token is cancelled at this timeout, which stops both the connect and the query.
    private static readonly TimeSpan PostgresCheckTimeout = TimeSpan.FromSeconds(3);

    public static IServiceCollection AddThroughlineHealthChecks(
        this IServiceCollection services, NpgsqlDataSource dataSource)
    {
        services.AddHealthChecks()
            .AddCheck(PostgresCheckName, new PostgresHealthCheck(dataSource), timeout: PostgresCheckTimeout);

        return services;
    }

    public static IEndpointRouteBuilder MapThroughlineHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        // Readiness runs every registered check
        endpoints.MapHealthChecks(ReadinessRoute).AllowAnonymous();

        // Liveness runs none: a Postgres outage must not get a working process restarted
        endpoints.MapHealthChecks(LivenessRoute, new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous();

        return endpoints;
    }
}