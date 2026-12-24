namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>The member is the tenant's last <c>quorum:admin</c> (F-005) → 409.</summary>
public sealed class LastTenantAdminException(Guid userId)
    : Exception($"User '{userId}' is the tenant's last admin and can't be removed.");
