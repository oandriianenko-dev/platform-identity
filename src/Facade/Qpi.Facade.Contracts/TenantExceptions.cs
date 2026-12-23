namespace Qpi.Facade.Contracts;

// Errors of the tenant use cases (F-004). Controllers map them to problem+json.

/// <summary>The request breaks a tenant rule: an invalid name, or an unknown <c>adminEmail</c> → 400.</summary>
public sealed class TenantValidationException(string message) : Exception(message);

/// <summary>The tenant doesn't exist → 404.</summary>
public sealed class TenantNotFoundException(Guid tenantId) : Exception($"Tenant '{tenantId}' was not found.");

/// <summary>The user isn't a member of the tenant → 404.</summary>
public sealed class MemberNotFoundException(Guid tenantId, Guid userId)
    : Exception($"User '{userId}' is not a member of tenant '{tenantId}'.");

/// <summary>A member tried to remove their own membership → 403. Members can't leave on their own (F-004).</summary>
public sealed class CannotRemoveSelfException() : Exception("You can't remove yourself from a tenant.");

/// <summary>The member is the tenant's last <c>quorum:admin</c> (F-005) → 409.</summary>
public sealed class LastTenantAdminException(Guid userId)
    : Exception($"User '{userId}' is the tenant's last admin and can't be removed.");
