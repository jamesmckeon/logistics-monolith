using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Wolverine.EntityFrameworkCore;

namespace Throughline.Common.Infrastructure;

public static class ModuleDbContextExtensions
{
    /// <summary>
    ///     Registers <typeparamref name="TContext" /> against the shared database with the standard
    ///     Postgres + snake_case conventions and Wolverine transactional inbox/outbox integration.
    ///     Connections come from the host's <see cref="NpgsqlDataSource" />, which every module shares:
    ///     all modules persist to one physical database, segregated by schema (each context's
    ///     <c>HasDefaultSchema</c>). The EF migrations-history table is placed in
    ///     <paramref name="schema" /> so each module owns its own migration ledger rather
    ///     than sharing a single <c>public.__EFMigrationsHistory</c> across modules.
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(
        this IServiceCollection services, string schema)
        where TContext : DbContext
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);

        return services.AddDbContextWithWolverineIntegration<TContext>((serviceProvider, o) =>
            o.UseNpgsql(serviceProvider.GetRequiredService<NpgsqlDataSource>(), npgsql =>
                    npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema))
                .UseSnakeCaseNamingConvention());
    }
}
