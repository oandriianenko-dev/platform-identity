using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;

namespace Qpi.Identity.Services.AspNetIdentity;

/// <summary><c>normalized_email</c>: trimmed and upper-cased (F-001). Also used for UserName, which is the email.</summary>
internal sealed class EmailLookupNormalizer : ILookupNormalizer
{
    [return: NotNullIfNotNull(nameof(email))]
    public string? NormalizeEmail(string? email) => email?.Trim().ToUpperInvariant();

    [return: NotNullIfNotNull(nameof(name))]
    public string? NormalizeName(string? name) => NormalizeEmail(name);
}
