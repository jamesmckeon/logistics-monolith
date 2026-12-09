using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace Throughline.Api.Health;

/// <summary>
///     Healthy when a query round trip to Postgres succeeds. A failure throws: the health check
///     service reports it as unhealthy and logs the exception, so no detail is returned from here.
/// </summary>
internal sealed class PostgresHealthCheck : IHealthCheck
{
    private readonly NpgsqlDataSource _dataSource;

    public PostgresHealthCheck(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var command = _dataSource.CreateCommand("SELECT 1");
        await command.ExecuteScalarAsync(cancellationToken);

        return HealthCheckResult.Healthy();
    }
}
