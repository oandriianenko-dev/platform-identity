using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Qpi.Identity.DataAccess.Design;

/// <summary>Lets <c>dotnet ef</c> create the context without starting the host.</summary>
internal sealed class IdentityModuleDbContextFactory : IDesignTimeDbContextFactory<IdentityModuleDbContext>
{
    public IdentityModuleDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<IdentityModuleDbContext>();
        IdentityModuleDbContext.Configure(builder, "Host=localhost;Database=qpi;Username=postgres;Password=postgres");
        return new IdentityModuleDbContext(builder.Options);
    }
}
