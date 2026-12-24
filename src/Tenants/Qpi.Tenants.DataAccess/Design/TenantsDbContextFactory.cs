using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Qpi.Tenants.DataAccess.Design;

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
