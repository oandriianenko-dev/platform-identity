using Qpi.Identity.Services.AspNetIdentity;

namespace Qpi.Identity.Tests.Unit;

/// <summary>F-001: <c>normalized_email</c> is the email trimmed and upper-cased.</summary>
public sealed class EmailNormalizationTests
{
    private readonly EmailLookupNormalizer _normalizer = new();

    [Theory]
    [InlineData("user@example.com", "USER@EXAMPLE.COM")]
    [InlineData("User@Example.COM", "USER@EXAMPLE.COM")]
    [InlineData("  user@example.com\t", "USER@EXAMPLE.COM")]
    public void Email_is_trimmed_and_upper_cased(string email, string expected) =>
        _normalizer.NormalizeEmail(email).ShouldBe(expected);

    [Fact]
    public void User_name_is_normalised_the_same_way_because_it_is_the_email() =>
        _normalizer.NormalizeName(" User@Example.com ").ShouldBe(_normalizer.NormalizeEmail("user@example.COM"));
}
