using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Qpi.Permissions.DataAccess.Design;

/// <summary>Lets <c>dotnet ef</c> create the context without starting the host.</summary>
internal sealed class PermissionsDbContextFactory : IDesignTimeDbContextFactory<PermissionsDbContext>
{
    public PermissionsDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<PermissionsDbContext>();
        PermissionsDbContext.Configure(builder, "Host=localhost;Database=qpi;Username=postgres;Password=postgres");
        return new PermissionsDbContext(builder.Options);
    }
}
