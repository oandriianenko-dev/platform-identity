using Qpi.Permissions.Contracts.Exceptions;
using Qpi.Permissions.Services.Rules;

namespace Qpi.Permissions.Tests.Unit;

public sealed class RoleRulesTests
{
    private static readonly string[] Catalogue = ["tenant.members.read", "tenant.roles.read", "tenant.roles.create"];

    [Fact]
    public void A_custom_role_grants_exactly_its_own_permissions()
    {
        var effective = RoleRules.EffectivePermissions(isSystem: false, ["tenant.roles.read", "tenant.members.read"], Catalogue);

        effective.ShouldBe(["tenant.members.read", "tenant.roles.read"]);
    }

    [Fact]
    public void A_custom_role_with_no_permissions_grants_nothing()
    {
        RoleRules.EffectivePermissions(isSystem: false, [], Catalogue).ShouldBeEmpty();
    }

    [Fact]
    public void The_system_role_grants_every_tenant_wide_permission_without_rows()
    {
        var effective = RoleRules.EffectivePermissions(isSystem: true, [], Catalogue);

        effective.ShouldBe(Catalogue.Order(StringComparer.Ordinal).ToList());
    }

    [Fact]
    public void The_system_role_grants_a_newly_added_permission()
    {
        string[] nextRelease = [.. Catalogue, "quorum.questionnaire.publish"];

        RoleRules.EffectivePermissions(isSystem: true, [], nextRelease).ShouldContain("quorum.questionnaire.publish");
    }

    [Theory]
    [InlineData("quorum:reviewer")]
    [InlineData("QUORUM:reviewer")]
    [InlineData("platform:admin")]
    [InlineData("  platform:ops")]
    public void Reserved_prefixes_are_refused_for_custom_roles(string name)
    {
        var ex = Should.Throw<RoleOperationException>(() => RoleRules.NormalizeCustomName(name));

        ex.Error.ShouldBe(RoleError.Invalid);
    }

    [Fact]
    public void A_default_role_may_keep_its_reserved_name_but_not_take_another()
    {
        RoleRules.NormalizeCustomName("quorum:editor", currentName: "quorum:editor").ShouldBe("quorum:editor");

        Should.Throw<RoleOperationException>(() => RoleRules.NormalizeCustomName("quorum:writer", currentName: "quorum:editor"))
            .Error.ShouldBe(RoleError.Invalid);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" a ")]
    [InlineData(null)]
    public void Too_short_names_are_refused(string? name)
    {
        Should.Throw<RoleOperationException>(() => RoleRules.NormalizeCustomName(name)).Error.ShouldBe(RoleError.Invalid);
    }

    [Fact]
    public void Too_long_names_are_refused()
    {
        Should.Throw<RoleOperationException>(() => RoleRules.NormalizeCustomName(new string('a', 65))).Error.ShouldBe(RoleError.Invalid);
    }

    [Theory]
    [InlineData("Reviewers", "Reviewers")]
    [InlineData("  Team leads ", "Team leads")]
    [InlineData("quorum-fans", "quorum-fans")]
    public void Valid_names_are_trimmed(string name, string expected)
    {
        RoleRules.NormalizeCustomName(name).ShouldBe(expected);
    }
}
