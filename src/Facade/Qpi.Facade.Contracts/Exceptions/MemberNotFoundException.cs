namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>The user isn't a member of the tenant → 404.</summary>
public sealed class MemberNotFoundException(Guid tenantId, Guid userId)
    : Exception($"User '{userId}' is not a member of tenant '{tenantId}'.");
