namespace Qpi.Identity.Contracts;

/// <summary>User lookups for other use cases (F-004: member list, platform tenant creation).</summary>
public interface IUserDirectory
{
    /// <summary>The user's ID, or <c>null</c> if no account has this email (letter case ignored).</summary>
    Task<Guid?> FindUserIdByEmailAsync(string email, CancellationToken ct);

    /// <summary>Emails of the given users. Unknown IDs are left out.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetEmailsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct);
}
