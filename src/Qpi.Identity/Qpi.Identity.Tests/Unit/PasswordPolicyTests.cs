using System.Buffers.Binary;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.DI;
using Qpi.Identity.Services.AspNetIdentity;
using Qpi.Identity.Services.Rules;

namespace Qpi.Identity.Tests.Unit;

/// <summary>F-001 password policy: 12–128 characters, no composition rules, NFKC before hashing, PBKDF2-SHA512 × 210,000.</summary>
public sealed class PasswordPolicyTests
{
    [Theory]
    [InlineData(11, "PasswordTooShort")]
    [InlineData(129, "PasswordTooLong")]
    public void Length_outside_12_to_128_is_rejected(int length, string code) =>
        PasswordPolicy.Validate(new string('a', length)).Single().Code.ShouldBe(code);

    [Theory]
    [InlineData(12)]
    [InlineData(128)]
    public void Length_at_the_limits_is_accepted(int length) =>
        PasswordPolicy.Validate(new string('a', length)).ShouldBeEmpty();

    [Theory]
    [InlineData("aaaaaaaaaaaa")]                      // no digit, upper case or symbol required
    [InlineData("correct horse battery staple")]      // passphrases with spaces
    [InlineData("пароль-на-українській")]             // any script
    public void No_composition_rules(string password) =>
        PasswordPolicy.Validate(password).ShouldBeEmpty();

    [Fact]
    public void Length_is_counted_in_code_points_not_utf16_units()
    {
        // 11 emoji are 22 UTF-16 units but 11 characters.
        PasswordPolicy.Validate(string.Concat(Enumerable.Repeat("😀", 11))).Single().Code.ShouldBe("PasswordTooShort");
        PasswordPolicy.Validate(string.Concat(Enumerable.Repeat("😀", 12))).ShouldBeEmpty();
    }

    [Fact]
    public void Length_is_counted_after_NFKC()
    {
        // "ﬁ" (one ligature character) normalises to "fi" (two).
        PasswordPolicy.Validate(new string('ﬁ', 6)).ShouldBeEmpty();
    }

    [Fact]
    public void Invalid_unicode_is_rejected()
    {
        PasswordPolicy.Validate("abcdefghijkl\uD800").Single().Code.ShouldBe("PasswordInvalidUnicode");
    }

    [Fact]
    public void Full_width_input_normalises_to_ascii() =>
        PasswordPolicy.TryNormalize("ｐａｓｓｗｏｒｄ１２３").ShouldBe("password123");

    [Fact]
    public void Hasher_verifies_an_NFKC_equivalent_password()
    {
        var hasher = BuildServices().GetRequiredService<IPasswordHasher<User>>();
        var user = new User();

        var hash = hasher.HashPassword(user, "ｃｏｒｒｅｃｔ ｈｏｒｓｅ");

        hasher.VerifyHashedPassword(user, hash, "correct horse").ShouldBe(PasswordVerificationResult.Success);
        hasher.VerifyHashedPassword(user, hash, "correct horsE").ShouldBe(PasswordVerificationResult.Failed);
        hash.ShouldNotContain("correct");
    }

    [Fact]
    public void Hash_is_pbkdf2_hmac_sha512_with_210000_iterations()
    {
        var hash = Convert.FromBase64String(BuildServices().GetRequiredService<IPasswordHasher<User>>().HashPassword(new User(), "correct horse battery"));

        // ASP.NET Core Identity v3 format: [0x01][prf][iterations][salt size][salt][subkey], big-endian.
        hash[0].ShouldBe((byte)0x01);
        BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(1)).ShouldBe(2u);  // KeyDerivationPrf.HMACSHA512
        BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(5)).ShouldBe(210_000u);
    }

    [Fact]
    public void Identity_options_match_the_spec_and_only_the_policy_validator_runs()
    {
        var services = BuildServices();
        var password = services.GetRequiredService<IOptions<IdentityOptions>>().Value.Password;

        password.RequiredLength.ShouldBe(12);
        password.RequireDigit.ShouldBeFalse();
        password.RequireLowercase.ShouldBeFalse();
        password.RequireUppercase.ShouldBeFalse();
        password.RequireNonAlphanumeric.ShouldBeFalse();
        services.GetRequiredService<IOptions<IdentityOptions>>().Value.User.RequireUniqueEmail.ShouldBeTrue();
        services.GetServices<IPasswordValidator<User>>().Single().ShouldBeOfType<PasswordPolicyValidator>();
    }

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddIdentityModule(new ConfigurationBuilder().Build())
            .BuildServiceProvider();
}
