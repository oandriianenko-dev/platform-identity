using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Qpi.Tenants.DataAccess;

/// <summary>The Tenants module's tables, in the <c>tenants</c> schema of <c>qpi</c>.</summary>
public sealed class TenantsDbContext(DbContextOptions<TenantsDbContext> options) : DbContext(options)
{
    public const string Schema = "tenants";

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<Membership> Memberships => Set<Membership>();

    public static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema(Schema);
        builder.ApplyConfigurationsFromAssembly(typeof(TenantsDbContext).Assembly);
    }
}

/// <summary>Lets <c>dotnet ef</c> create the context without starting the host.</summary>
internal sealed class TenantsDbContextFactory : IDesignTimeDbContextFactory<TenantsDbContext>
{
    public TenantsDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<TenantsDbContext>();
        TenantsDbContext.Configure(builder, "Host=localhost;Database=qpi;Username=postgres;Password=postgres");
        return new TenantsDbContext(builder.Options);
    }
}
