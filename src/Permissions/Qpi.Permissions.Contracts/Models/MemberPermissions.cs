namespace Qpi.Permissions.Contracts.Models;

/// <summary>A member's role and effective permission codes. <see cref="Role"/> is <c>null</c> if the member has no role.</summary>
public sealed record MemberPermissions(string? Role, IReadOnlyList<string> Permissions);
