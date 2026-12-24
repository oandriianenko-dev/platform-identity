using System.Text.RegularExpressions;
using Qpi.Tenants.Contracts.Exceptions;

namespace Qpi.Tenants.Services.Rules;

/// <summary>The F-004 name and slug rules.</summary>
internal static partial class TenantNameRules
{
    public const int MinNameLength = 2;
    public const int MaxNameLength = 64;
    public const int MinSlugLength = 2;
    public const int MaxSlugLength = 128;

    /// <summary>
    /// Trims the name and checks it: 2–64 characters; Latin letters, digits, spaces and <c>- _ . &amp; '</c> only;
    /// a slug of at least 2 characters. Throws <see cref="InvalidTenantNameException"/> otherwise.
    /// </summary>
    public static (string Name, string Slug) Validate(string? name)
    {
        var trimmed = name?.Trim() ?? "";

        if (trimmed.Length is < MinNameLength or > MaxNameLength)
            throw new InvalidTenantNameException($"The tenant name must be {MinNameLength}–{MaxNameLength} characters long.");

        if (!AllowedCharacters().IsMatch(trimmed))
            throw new InvalidTenantNameException("The tenant name may only contain Latin letters, digits, spaces and - _ . & '.");

        var slug = ToSlug(trimmed);
        if (slug.Length < MinSlugLength)
            throw new InvalidTenantNameException($"The tenant name must contain at least {MinSlugLength} letters or digits.");

        // Can't happen for a valid name (at most 64 characters), but the slug limit is a rule of its own.
        if (slug.Length > MaxSlugLength)
            throw new InvalidTenantNameException($"The tenant name produces a slug longer than {MaxSlugLength} characters.");

        return (trimmed, slug);
    }

    /// <summary>
    /// Lower-cases the name, replaces every run of characters other than <c>a–z</c> and <c>0–9</c> with one <c>-</c>,
    /// and trims <c>-</c> from both ends: <c>Tenant Brand One</c> → <c>tenant-brand-one</c>, <c>Acme &amp; Co.</c> → <c>acme-co</c>.
    /// </summary>
    public static string ToSlug(string name) =>
        NonSlugCharacters().Replace(name.ToLowerInvariant(), "-").Trim('-');

    [GeneratedRegex(@"^[A-Za-z0-9 \-_.&']+\z")]
    private static partial Regex AllowedCharacters();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugCharacters();
}
