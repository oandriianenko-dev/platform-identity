using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;
using Qpi.Facade.Controllers.Authorization;

namespace Qpi.Api;

/// <summary>
/// The OpenAPI document served at <c>/openapi/v1.json</c> and shown at <c>/docs</c>.
/// Descriptions come from the XML doc comments in <c>Qpi.Facade.Contracts</c> and <c>Qpi.Facade.Controllers</c>.
/// </summary>
internal static class OpenApiSetup
{
    private const string BearerScheme = "Bearer";

    public static IServiceCollection AddQpiOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(o =>
        {
            o.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "platform-identity",
                    Version = "v1",
                    Description = """
                        Sign-up, login, tenants, memberships, roles and permissions for the company platform.

                        **Authentication:** send the access token from `POST /api/v1/auth/login` as `Authorization: Bearer <token>`.
                        The token identifies only the user; tenant-scoped endpoints take the tenant from the `{tenantId}` route parameter.

                        **Errors** are RFC 9457 `application/problem+json`. On tenant-scoped endpoints:
                        `401` no valid token, `404` not a member of the tenant (same as a tenant that doesn't exist), `403` member without the permission.
                        """,
                };

                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Access token (RS256, 10 minutes) from `POST /api/v1/auth/login`.",
                };
                return Task.CompletedTask;
            });

            // The pipeline's responses, documented once here instead of on every action (an action's own description wins).
            o.AddOperationTransformer((operation, context, _) =>
            {
                var metadata = context.Description.ActionDescriptor.EndpointMetadata;
                operation.Responses ??= new OpenApiResponses();

                if (metadata.OfType<EnableRateLimitingAttribute>().Any())
                    operation.Responses.TryAdd("429", Problem("Too many requests from your IP address. Try again later."));

                // Every endpoint needs a token unless it's [AllowAnonymous].
                if (metadata.OfType<IAllowAnonymous>().Any())
                    return Task.CompletedTask;

                operation.Security ??= [];
                operation.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = [],
                });
                operation.Responses.TryAdd("401", Problem("No valid access token."));

                if (context.Description.RelativePath?.Contains("{tenantId}", StringComparison.Ordinal) == true)
                    operation.Responses.TryAdd("404", Problem("You aren't a member of the tenant, or it doesn't exist (the same answer, so tenant IDs can't be probed)."));

                var required = metadata.OfType<HasPermissionAttribute>().Select(a => a.PermissionCode)
                    .Concat(metadata.OfType<HasPlatformPermissionAttribute>().Select(a => a.PermissionCode))
                    .ToList();
                if (required.Count > 0)
                    operation.Responses.TryAdd("403", Problem($"You lack the permission {string.Join(", ", required.Select(c => $"`{c}`"))}."));

                return Task.CompletedTask;
            });
        });

    private static OpenApiResponse Problem(string description) => new()
    {
        Description = description,
        Content = new Dictionary<string, OpenApiMediaType>
        {
            ["application/problem+json"] = new() { Schema = new OpenApiSchemaReference(nameof(ProblemDetails)) },
        },
    };
}
