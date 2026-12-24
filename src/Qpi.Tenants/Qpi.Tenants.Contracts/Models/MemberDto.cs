namespace Qpi.Tenants.Contracts.Models;

public sealed record MemberDto(Guid UserId, DateTimeOffset JoinedAt);
