using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Qpi.Api.Setup;
using Qpi.Events;
using Qpi.Facade.Controllers.Authorization;
using Qpi.Facade.Controllers.RateLimiting;
using Qpi.Facade.DI;
using Qpi.Identity.DI;
using Qpi.Permissions.DI;
using Qpi.Tenants.DI;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Local secrets (signing key, platform admins): git-ignored, never committed. Development only.
if (builder.Environment.IsDevelopment())
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);

builder.Services.AddSingleton(TimeProvider.System);

builder.Services
    .AddInMemoryEvents()                                   // Qpi.Events: publisher + dispatcher
    .AddIdentityModule(builder.Configuration)
    .AddTenantsModule(builder.Configuration)               // also registers its IDomainEventsHandler implementations
    .AddPermissionsModule(builder.Configuration)           // also registers its IDomainEventsHandler implementations
    .AddFacade();                                          // Qpi.Facade.DI: facade services + permission authorization

builder.Services.AddControllers()
    .AddApplicationPart(typeof(HasPermissionAttribute).Assembly);  // controllers live in Qpi.Facade.Controllers
builder.Services.AddProblemDetails();
builder.Services.AddQpiOpenApi();                          // API docs from XML comments, see OpenApiSetup

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.ConfigureOptions<JwtBearerSetup>();
builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());  // [AllowAnonymous] opts out

// Sign-up per client IP, in memory (F-001; Redis-backed later, architecture Q8). Read per request, so test hosts can override it.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(RateLimitPolicies.SignUp, http =>
    {
        var config = http.RequestServices.GetRequiredService<IConfiguration>().GetSection("RateLimiting:SignUp");
        return RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = config.GetValue("PermitLimit", 10),
            Window = TimeSpan.FromSeconds(config.GetValue("WindowSeconds", 600)),
            QueueLimit = 0,
        });
    });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseRouting();              // route values ({tenantId}) are known from here on
app.UseRateLimiter();          // [EnableRateLimiting] → 429
app.UseAuthentication();       // the user (sub) is known from here on
app.UseTenantMembership();     // not a member of {tenantId} → 404
app.UseAuthorization();        // [HasPermission] → 403

app.MapControllers();

// API docs: the OpenAPI document and its UI (/docs). Not served in Production.
if (!app.Environment.IsProduction())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference("/docs", o => o.WithTitle("platform-identity API")).AllowAnonymous();
}

app.Run();

public partial class Program;
