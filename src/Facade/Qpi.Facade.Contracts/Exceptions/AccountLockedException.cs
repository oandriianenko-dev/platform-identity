namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>Too many failed logins: the account is locked until <see cref="LockoutEnd"/> (423).</summary>
/// <param name="lockoutEnd">When login is allowed again.</param>
public sealed class AccountLockedException(DateTimeOffset lockoutEnd)
    : Exception("The account is temporarily locked after too many failed logins. Try again later.")
{
    /// <summary>When login is allowed again.</summary>
    public DateTimeOffset LockoutEnd { get; } = lockoutEnd;
}
