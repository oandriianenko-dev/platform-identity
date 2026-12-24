using Qpi.Identity.DataAccess.Entities;

namespace Qpi.Identity.Services.Rules;

/// <summary>
/// F-002 lockout on the user's fields: 5 failures, each within an hour of the previous one, lock the account for an hour.
/// ASP.NET Core Identity's own counter has no reset window and reads the system clock, so these rules use the given time
/// (from <see cref="TimeProvider"/>) and the Identity options are set to the same values.
/// </summary>
internal static class LockoutRules
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan Window = TimeSpan.FromHours(1);
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromHours(1);

    public static bool IsLockedOut(User user, DateTimeOffset now) => user.LockoutEnd > now;

    public static void RecordFailure(User user, DateTimeOffset now)
    {
        // The count restarts when the previous failure is more than an hour old (or there is none).
        user.AccessFailedCount = user.LastFailedAt is { } last && now - last <= Window
            ? user.AccessFailedCount + 1
            : 1;
        user.LastFailedAt = now;

        if (user.AccessFailedCount >= MaxFailedAttempts)
        {
            user.LockoutEnd = now + LockoutDuration;
            user.AccessFailedCount = 0;
        }
    }

    public static void RecordSuccess(User user)
    {
        user.AccessFailedCount = 0;
        user.LastFailedAt = null;
    }
}
