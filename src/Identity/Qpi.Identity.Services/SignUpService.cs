using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Qpi.Events.Contracts;
using Qpi.Identity.Contracts;
using Qpi.Identity.Contracts.Exceptions;
using Qpi.Identity.Contracts.Models;
using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.Events.Contracts;

namespace Qpi.Identity.Services;

internal sealed class SignUpService(UserManager<User> users, IEventPublisher events, TimeProvider clock) : ISignUpService
{
    private static readonly EmailAddressAttribute EmailFormat = new();

    public async Task<SignUpResult> SignUpAsync(SignUpParameters parameters, CancellationToken ct)
    {
        // 1. Validate everything up front, so the response lists every broken rule (F-001 AC 5).
        var email = parameters.Email.Trim();
        var emailErrors = ValidateEmail(email);
        var passwordErrors = new List<string>();
        foreach (var validator in users.PasswordValidators)
        {
            var result = await validator.ValidateAsync(users, new User(), parameters.Password);
            passwordErrors.AddRange(result.Errors.Select(e => e.Description));
        }
        if (emailErrors.Count > 0 || passwordErrors.Count > 0)
            throw new SignUpValidationException(emailErrors, passwordErrors);

        // 2. Hash (in memory, NFKC first) and insert in one local transaction.
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            Email = email,
            UserName = email,
            CreatedAt = clock.GetUtcNow(),
        };

        IdentityResult created;
        try
        {
            created = await users.CreateAsync(user, parameters.Password);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A concurrent sign-up with the same email won the race; the unique index decides.
            throw new EmailAlreadyRegisteredException();
        }

        if (!created.Succeeded)
        {
            if (created.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
                throw new EmailAlreadyRegisteredException();
            throw new InvalidOperationException($"Creating the user failed: {string.Join(", ", created.Errors.Select(e => e.Code))}");
        }

        // 3. After commit only (architecture: publish after commit, never before).
        await events.PublishAsync(new UserRegistered(user.Id, email, parameters.TenantName, user.CreatedAt), ct);

        return new SignUpResult(user.Id);
    }

    private static List<string> ValidateEmail(string email)
    {
        if (email.Length == 0)
            return ["Email is required."];
        if (email.Length > User.EmailMaxLength)
            return [$"Email must be at most {User.EmailMaxLength} characters long."];
        if (!EmailFormat.IsValid(email))
            return ["Email is not a valid email address."];
        return [];
    }
}
