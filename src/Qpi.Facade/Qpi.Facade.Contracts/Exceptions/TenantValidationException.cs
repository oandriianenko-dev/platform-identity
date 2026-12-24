namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>The request breaks a tenant rule: an invalid name, or an unknown <c>adminEmail</c> → 400.</summary>
public sealed class TenantValidationException(string message) : Exception(message);
