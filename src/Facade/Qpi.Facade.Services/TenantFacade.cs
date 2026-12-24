using Qpi.Facade.Contracts;
using Qpi.Facade.Contracts.Exceptions;
using Qpi.Facade.Contracts.Models;
using Qpi.Identity.Contracts;
using Qpi.Permissions.Contracts;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.Contracts.Exceptions;
using Qpi.Tenants.Contracts.Models;

namespace Qpi.Facade.Services;

internal sealed class TenantFacade(
    IMembershipService memberships,
    ITenantService tenants,
    ITenantMembersService members,
    IUserDirectory users,
    IAdminGuardService adminGuard) : ITenantFacade
{
    public Task<bool> IsMemberAsync(Guid userId, Guid tenantId, CancellationToken ct) =>
        memberships.IsMemberAsync(tenantId, userId, ct);

    public async Task<IReadOnlyList<TenantResponse>> GetMyTenantsAsync(Guid userId, CancellationToken ct) =>
        [.. (await tenants.ListForUserAsync(userId, ct)).Select(ToResponse)];

    public async Task<TenantDetailsResponse> GetTenantAsync(Guid tenantId, CancellationToken ct)
    {
        var tenant = await tenants.FindAsync(tenantId, ct) ?? throw new TenantNotFoundException(tenantId);
        return new TenantDetailsResponse(tenant.Id, tenant.Name, tenant.Slug, tenant.CreatedAt);
    }

    public async Task<TenantResponse> CreateTenantAsync(Guid platformAdminId, CreateTenantRequest request, CancellationToken ct)
    {
        // Identity, then Tenants: two separate steps, no shared transaction (F-004).
        var adminUserId = await users.FindUserIdByEmailAsync(request.AdminEmail, ct)
            ?? throw new TenantValidationException($"No user has the email '{request.AdminEmail}'.");

        try
        {
            // Tenants checks the name (rules and slug availability) and creates the tenant with its only member.
            var tenant = await tenants.CreateAsync(new CreateTenantParameters(request.Name, adminUserId, platformAdminId), ct);
            return ToResponse(tenant);
        }
        catch (InvalidTenantNameException ex)
        {
            throw new TenantValidationException(ex.Message);
        }
        catch (TenantSlugTakenException)
        {
            throw new TenantNameTakenException(request.Name);
        }
    }

    public async Task<TenantResponse> RenameTenantAsync(Guid tenantId, RenameTenantRequest request, CancellationToken ct)
    {
        try
        {
            var tenant = await tenants.RenameAsync(tenantId, request.Name, ct) ?? throw new TenantNotFoundException(tenantId);
            return ToResponse(tenant);
        }
        catch (InvalidTenantNameException ex)
        {
            throw new TenantValidationException(ex.Message);
        }
        catch (TenantSlugTakenException)
        {
            throw new TenantNameTakenException(request.Name);
        }
    }

    public async Task DeleteTenantAsync(Guid tenantId, CancellationToken ct)
    {
        if (!await tenants.DeleteAsync(tenantId, ct))
            throw new TenantNotFoundException(tenantId);
    }

    public async Task<IReadOnlyList<MemberResponse>> GetMembersAsync(Guid tenantId, CancellationToken ct)
    {
        // User IDs from Tenants + emails from Identity (F-004).
        var list = await members.ListAsync(tenantId, ct);
        var emails = await users.GetEmailsAsync([.. list.Select(m => m.UserId)], ct);
        return [.. list.Select(m => new MemberResponse(m.UserId, emails.GetValueOrDefault(m.UserId), m.JoinedAt))];
    }

    public async Task RemoveMemberAsync(Guid actingUserId, Guid tenantId, Guid userId, CancellationToken ct)
    {
        if (userId == actingUserId)
            throw new CannotRemoveSelfException();

        // Permissions, then Tenants: two separate steps, so two admins removing each other at once may both pass (accepted, F-004).
        if (await adminGuard.IsLastAdminAsync(tenantId, userId, ct))
            throw new LastTenantAdminException(userId);

        if (!await members.RemoveAsync(tenantId, userId, ct))
            throw new MemberNotFoundException(tenantId, userId);
    }

    private static TenantResponse ToResponse(TenantDto t) => new(t.Id, t.Name, t.Slug);
}
