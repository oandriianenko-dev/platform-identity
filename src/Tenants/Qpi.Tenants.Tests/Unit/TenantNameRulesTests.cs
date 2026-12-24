using Qpi.Tenants.Contracts.Exceptions;
using Qpi.Tenants.Services.Rules;

namespace Qpi.Tenants.Tests.Unit;

/// <summary>F-004 "Name and slug rules".</summary>
public sealed class TenantNameRulesTests
{
    [Theory]
    [InlineData("Tenant Brand One", "tenant-brand-one")]
    [InlineData("Acme & Co.", "acme-co")]
    [InlineData("ACME", "acme")]
    [InlineData("Acme!", "acme")]
    [InlineData("  --Hello__World..  ", "hello-world")]
    [InlineData("O'Brien's Bakery", "o-brien-s-bakery")]
    [InlineData("Team 42", "team-42")]
    [InlineData("a.b-c_d", "a-b-c-d")]
    public void Slug_is_lower_case_with_one_dash_per_run_of_other_characters_and_no_dashes_at_the_ends(string name, string slug) =>
        TenantNameRules.ToSlug(name).ShouldBe(slug);

    [Theory]
    [InlineData("Tenant Brand One", "Tenant Brand One", "tenant-brand-one")]
    [InlineData("  Acme  ", "Acme", "acme")]
    [InlineData("AB", "AB", "ab")]
    [InlineData("Acme & Co.", "Acme & Co.", "acme-co")]
    [InlineData("O'Brien_Co-op 2", "O'Brien_Co-op 2", "o-brien-co-op-2")]
    public void Valid_name_is_trimmed_and_gets_its_slug(string input, string name, string slug) =>
        TenantNameRules.Validate(input).ShouldBe((name, slug));

    [Fact]
    public void Name_of_64_characters_is_valid_and_its_slug_fits()
    {
        var name = new string('a', 64);

        var (_, slug) = TenantNameRules.Validate(name);

        slug.Length.ShouldBeLessThanOrEqualTo(TenantNameRules.MaxSlugLength);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData(" A ")]
    public void Name_shorter_than_2_characters_after_trimming_is_rejected(string? name) =>
        Should.Throw<InvalidTenantNameException>(() => TenantNameRules.Validate(name));

    [Fact]
    public void Name_longer_than_64_characters_is_rejected() =>
        Should.Throw<InvalidTenantNameException>(() => TenantNameRules.Validate(new string('a', 65)));

    [Theory]
    [InlineData("Моя компанія")]
    [InlineData("Café")]
    [InlineData("Acme!")]
    [InlineData("Acme@Co")]
    [InlineData("Tab\tName")]
    [InlineData("Acme (EU)")]
    public void Name_with_characters_outside_the_allowed_set_is_rejected(string name) =>
        Should.Throw<InvalidTenantNameException>(() => TenantNameRules.Validate(name));

    [Theory]
    [InlineData("&&")]
    [InlineData("A.")]
    [InlineData("- _")]
    public void Name_whose_slug_is_shorter_than_2_characters_is_rejected(string name) =>
        Should.Throw<InvalidTenantNameException>(() => TenantNameRules.Validate(name));
}
