using Microsoft.AspNetCore.Identity;
using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.Services.Rules;

namespace Qpi.Identity.Services.AspNetIdentity;

/// <summary>
/// Replaces ASP.NET Core Identity's default validator: same 12-character minimum, plus the 128 maximum,
/// counted in code points so a passphrase in any script is measured fairly.
/// </summary>
internal sealed class PasswordPolicyValidator : IPasswordValidator<User>
{
    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user, string? password)
    {
        var errors = PasswordPolicy.Validate(password ?? string.Empty);
        return Task.FromResult(errors.Count == 0 ? IdentityResult.Success : IdentityResult.Failed([.. errors]));
    }
}
