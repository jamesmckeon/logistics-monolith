using Azure.Identity;
using Throughline.Api.Database;

namespace Throughline.Api.Tests.Database;

[Category("Unit")]
internal sealed class ThroughlineDataSourceTests
{
    private const string ConnectionStringWithPassword =
        "Host=localhost;Database=throughline;Username=throughline;Password=secret";

    [TestCase("")]
    [TestCase("  ")]
    public void Create_BlankConnectionString_Throws(string connectionString)
    {
        Assert.That(
            () => ThroughlineDataSource.Create(connectionString, new DefaultAzureCredential()),
            Throws.ArgumentException);
    }

    // Entra authentication refuses a connection string with a password when the data source is
    // built, so one that builds signs in with the password
    [Test]
    public void Create_ConnectionStringWithPassword_DoesNotUseEntra()
    {
        Assert.That(
            () => ThroughlineDataSource.Create(ConnectionStringWithPassword, new DefaultAzureCredential())
                .Dispose(),
            Throws.Nothing);
    }
}
