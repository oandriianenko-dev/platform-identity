namespace Qpi.Identity.Contracts.Exceptions;

/// <summary>Too many failed logins: refused until <see cref="LockoutEnd"/> (F-002 AC 8).</summary>
public sealed class UserLockedOutException(DateTimeOffset lockoutEnd) : Exception("The account is temporarily locked.")
{
    public DateTimeOffset LockoutEnd { get; } = lockoutEnd;
}
