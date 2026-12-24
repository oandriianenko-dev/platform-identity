namespace Qpi.Facade.Contracts.Models;

/// <summary>A member of a tenant.</summary>
/// <param name="UserId">The member's user ID.</param>
/// <param name="Email">The member's email; <c>null</c> only if Identity doesn't know the user.</param>
/// <param name="JoinedAt">When the user became a member (UTC).</param>
public sealed record MemberResponse(Guid UserId, string? Email, DateTimeOffset JoinedAt);
