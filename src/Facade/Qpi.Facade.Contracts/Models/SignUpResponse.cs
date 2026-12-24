namespace Qpi.Facade.Contracts.Models;

/// <summary>The created user. There's no tenant ID yet: the tenant is created asynchronously right after sign-up.</summary>
/// <param name="UserId">The new user's ID (UUIDv7).</param>
public sealed record SignUpResponse(Guid UserId);
