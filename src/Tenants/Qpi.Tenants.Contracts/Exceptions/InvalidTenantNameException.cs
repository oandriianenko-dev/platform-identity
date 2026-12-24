namespace Qpi.Tenants.Contracts.Exceptions;

/// <summary>The tenant name breaks the F-004 name or slug rules (length, allowed characters, slug too short).</summary>
public sealed class InvalidTenantNameException(string message) : Exception(message);
