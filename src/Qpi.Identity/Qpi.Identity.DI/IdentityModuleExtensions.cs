using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Qpi.Identity.Contracts;
using Qpi.Identity.DataAccess;
using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.Services;
using Qpi.Identity.Services.AspNetIdentity;
using Qpi.Identity.Services.Rules;
using Qpi.Identity.Services.Settings;
using Qpi.Identity.Services.Tokens;

namespace Qpi.Identity.DI;

public static class IdentityModuleExtensions
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        // Configuration is read when services are resolved, so test hosts can override it.
        services.AddDbContext<IdentityModuleDbContext>((sp, o) => IdentityModuleDbContext.Configure(o, sp.GetRequiredService<IConfiguration>().GetConnectionString("Qpi")
            ?? throw new InvalidOperationException("Connection string 'Qpi' is missing.")));

        // Feature services are registered below (F-001, F-002, F-003).

        // F-001: ASP.NET Core Identity in API-only mode (architecture Q5), with the spec's password policy.
        services.AddIdentityCore<User>(o =>
            {
                o.Password.RequiredLength = PasswordPolicy.MinLength;
                o.Password.RequireDigit = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequiredUniqueChars = 1;
                o.User.RequireUniqueEmail = true;
                o.User.AllowedUserNameCharacters = string.Empty;  // UserName is the email; the email rules apply instead

                // F-002: the same values LockoutRules applies with the one-hour reset window around them.
                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = LockoutRules.MaxFailedAttempts;
                o.Lockout.DefaultLockoutTimeSpan = LockoutRules.LockoutDuration;
            })
            .AddEntityFrameworkStores<IdentityModuleDbContext>();
        services.Configure<PasswordHasherOptions>(o => o.IterationCount = PasswordPolicy.HashIterations);
        services.Replace(ServiceDescriptor.Scoped<IPasswordHasher<User>, NfkcPasswordHasher>());
        services.Replace(ServiceDescriptor.Scoped<ILookupNormalizer, EmailLookupNormalizer>());
        services.RemoveAll<IPasswordValidator<User>>();
        services.AddScoped<IPasswordValidator<User>, PasswordPolicyValidator>();

        services.AddScoped<ISignUpService, SignUpService>();
        services.AddScoped<IUserDirectory, UserDirectory>();

        // F-002: login, logout, access tokens and the JWKS. The key is read on first use, so test hosts can override it.
        services.AddOptions<JwtOptions>().BindConfiguration(JwtOptions.Section);
        services.AddSingleton<SigningKey>();
        services.AddSingleton<ISigningKeys>(sp => sp.GetRequiredService<SigningKey>());
        services.AddSingleton<AccessTokenIssuer>();
        services.AddScoped<IAuthService, AuthService>();

        return services;
    }

    /// <summary>
    /// Applies the Identity module's pending migrations to its <c>identity</c> schema. Run by <c>Qpi.MigrationsRunner</c>,
    /// never at app startup.
    /// </summary>
    public static async Task MigrateIdentityDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database.MigrateAsync(ct);
    }
}
