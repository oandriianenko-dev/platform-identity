namespace Qpi.Facade.Controllers.RateLimiting;

/// <summary>Rate limiter policy names. The host registers the policies (<c>AddRateLimiter</c>).</summary>
public static class RateLimitPolicies
{
    /// <summary>Sign-up, per client IP (F-001: limits account enumeration).</summary>
    public const string SignUp = "sign-up";
}
