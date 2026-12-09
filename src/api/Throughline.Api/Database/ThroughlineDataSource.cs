using Azure.Core;
using Microsoft.Azure.PostgreSQL.Auth;
using Npgsql;

namespace Throughline.Api.Database;

internal static class ThroughlineDataSource
{
    /// <summary>
    ///     Builds the data source every connection the API makes comes from: EF's, Wolverine's and the
    ///     health check's. A connection string without a password signs in through Entra as the identity
    ///     <paramref name="credential" /> gets a token for, with the role named by its <c>Username</c>.
    ///     A connection string with a password signs in with it.
    /// </summary>
    public static NpgsqlDataSource Create(string connectionString, TokenCredential credential)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var builder = new NpgsqlDataSourceBuilder(connectionString);

        if (string.IsNullOrEmpty(builder.ConnectionStringBuilder.Password))
        {
            builder.UseEntraAuthentication(credential);
        }

        return builder.Build();
    }
}
