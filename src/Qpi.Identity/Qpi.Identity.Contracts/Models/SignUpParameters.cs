namespace Qpi.Identity.Contracts.Models;

/// <param name="TenantName">Not stored by Identity; passed on in <c>UserRegistered</c> (F-004 creates the tenant).</param>
public sealed record SignUpParameters(string Email, string Password, string TenantName);
