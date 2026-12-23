using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Qpi.Tests.Common;

/// <summary>
/// One Postgres container per test assembly. Register it in each test project with
/// <c>[assembly: AssemblyFixture(typeof(PostgresFixture))]</c>.
/// Every <see cref="QpiApiFactory"/> gets its own fresh database in this container.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    /// <summary>Connection string to a new, empty database (created on first connect by EF migrations).</summary>
    public string NewDatabaseConnectionString()
    {
        var builder = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = $"qpi_test_{Guid.NewGuid():N}",
        };
        return builder.ConnectionString;
    }
}
