# F-005: Permission matrix and authorization (platform-identity's part)

This spec covers **only this repo's part** of the feature. The overview across services lives in the parent GitHub issue.

| | |
|---|---|
| **Status** | Draft |
| **Parent issue** | TBD |
| **Other parts** | The SPA (role editor, hides actions the user can't do); Quorum services (ask Identity on every request) |
| **Depends on** | F-004 (`TenantCreated`, `TenantDeleted`, `MemberRemoved`; memberships), F-002 (`{tenantId}` route, membership middleware) |
| **Decisions** | [architecture.md](../../architecture.md): permissions aren't in the token and are checked on every request; [Decisions](#decisions) below |
| **Module** | Permissions |

## Problem

> As a **tenant admin**, I want my tenant to start with sensible roles, and to add my own roles with their own permissions later, so that access matches how my organisation works.

> As a **service** (Identity itself or a Quorum API), I want to check on every request whether the current user may perform an action in a tenant, so that a permission change takes effect immediately.

## Scope

**In scope:**
- **A permission matrix per tenant**, created when `TenantCreated` arrives: the default roles and their permissions are **copied into the tenant**, and the user named in the event (`adminUserId`) gets the **`quorum:admin`** role.
- **Permission catalogue** with two scopes: **tenant-wide** permissions (combined into tenant roles) and **platform-wide** permissions (held only by `platform:admin`). Codes are defined by developers; tenants combine tenant-wide codes into roles.
- **The `platform:admin` role** and the `[HasPlatformPermission]` check, kept minimal (see [Platform admin](#platform-admin)).
- **Custom roles:** a tenant can add roles, edit their permissions and delete them.
- **One role per member.** Assigning a role replaces the previous one.
- **Checking permissions on every request**, with no caching for now: changes take effect instantly.
- **An endpoint for other services and the SPA** to ask "what can I do in this tenant?".
- Cleaning up when `TenantDeleted` or `MemberRemoved` arrives.

**Out of scope** (cut on purpose, may come later):
- **Several roles per member** (a later feature).
- **Caching** permission checks (later, with Redis).
- Any platform role other than `platform:admin`, and managing platform admins through the API.
- An audit history of role and matrix changes.
- Per-resource permissions (for example "can edit only this folder").
- **Concurrency control on edits** (`ETag` / `If-Match`): the last write wins.

## Acceptance criteria

1. **Given** a `TenantCreated` event, **when** it's handled, **then** the tenant has its own copies of the default roles with their default permissions, and `adminUserId` holds `quorum:admin` in that tenant.
2. **Given** `TenantCreated` is handled twice, **when** the second run happens, **then** nothing is duplicated.
3. **Given** tenant A changes the permissions of its `quorum:editor`, **when** a `quorum:editor` in tenant B makes a request, **then** nothing has changed in tenant B.
4. **Given** a member with `tenant.roles.create`, **when** they create a role with a set of tenant-wide permissions, **then** the role exists in that tenant only.
5. **Given** a role is assigned to a member who already has a role, **when** the assignment is saved, **then** the member has only the new role.
6. **Given** a permission is removed from a role, **when** a member with that role makes their next request, **then** it's denied with `403` immediately, even though their access token hasn't expired.
7. **Given** a request to edit, delete or reassign away the **last** `quorum:admin` of a tenant, **when** it's processed, **then** it's rejected with `409`.
8. **Given** `quorum:admin`, **when** anyone tries to edit its permissions, rename it or delete it, **then** it's rejected with `409`. It always has every tenant-wide permission, including ones added in future releases.
9. **Given** a role still assigned to members, **when** someone tries to delete it, **then** it's rejected with `409`.
10. **Given** a member of tenant A, **when** a Quorum service (or the SPA) calls `GET /api/v1/tenants/A/me/permissions` with the user's token, **then** it gets that member's current permission codes. A non-member gets `404` (membership middleware).
11. **Given** a role with a **platform-wide** permission in the request, **when** a tenant tries to create or update it, **then** it's rejected with `400`. Tenants can only use tenant-wide permissions.
12. **Given** a `TenantDeleted` event, **when** it's handled, **then** all of that tenant's roles, role permissions and assignments are deleted. **Given** a `MemberRemoved` event, **then** that member's assignment is deleted.

## Domain model

#### Permission (`permissions.permissions`): the catalogue

| Field | Type | Rules |
|---|---|---|
| `code` | text | Primary key, for example `tenant.members.manage`, `quorum.questionnaire.publish`, `platform.tenants.delete` |
| `scope` | text | `tenant` or `platform` |
| `description` | text | Shown in the role editor |

Codes come from `PermissionCodes` in `Qpi.Facade.Contracts`. The facade passes the catalogue to the Permissions module when `Qpi.MigrationsRunner` seeds the database, which inserts any new codes (architecture Q20). Tenants never create codes.

#### Role (`permissions.roles`)

| Field | Type | Rules |
|---|---|---|
| `id` | uuid (v7) | Primary key |
| `tenant_id` | uuid | Required: roles belong to one tenant |
| `name` | text | Unique per tenant, 2–64 characters. Default roles use the `quorum:` prefix; custom roles may not start with `quorum:` or `platform:` (reserved). |
| `is_system` | bool | `true` only for `quorum:admin`: can't be edited or deleted, and implicitly has every tenant-wide permission |
| `created_at`, `updated_at` | timestamptz | Required |

#### RolePermission (`permissions.role_permissions`): the matrix

| Field | Type | Rules |
|---|---|---|
| `role_id` | uuid | FK → roles, on delete cascade |
| `permission_code` | text | FK → permissions. Tenant-scope codes only (checked by the service, AC11). |
| | | Primary key (`role_id`, `permission_code`) |

`quorum:admin` has no rows here: being the system role is what grants it every tenant-wide permission.

#### MemberRole (`permissions.member_roles`)

| Field | Type | Rules |
|---|---|---|
| `tenant_id` | uuid | Required |
| `user_id` | uuid | Required. References the Tenants membership by IDs only. |
| `role_id` | uuid | FK → roles (on delete restrict, so a role in use can't be deleted) |
| | | **Primary key (`tenant_id`, `user_id`)**: one role per member |

### Default roles (copied into each new tenant)

| Role | Permissions (initial set) |
|---|---|
| **`quorum:admin`** | Every tenant-wide permission (system role, not editable) |
| **`quorum:editor`** | `tenant.members.read`, `quorum.*` build and publish permissions |
| **`quorum:viewer`** | `tenant.members.read`, `quorum.*` read permissions |

The `quorum.*` permission codes are added to `PermissionCodes` when the Quorum features that check them are specified. The copies in each tenant are editable (except `quorum:admin`). When a new permission ships later, only `quorum:admin` gets it automatically; tenants add it to other roles themselves.

**Platform-wide roles** use the `platform:` prefix. There's only one: `platform:admin` (see [Platform admin](#platform-admin)).

### Permission codes used in this spec

| Code | Scope | Allows |
|---|---|---|
| `tenant.roles.read` | tenant | List roles and the permission catalogue |
| `tenant.roles.create` | tenant | Create a role |
| `tenant.roles.update` | tenant | Rename a role and change its permissions |
| `tenant.roles.delete` | tenant | Delete a role |
| `tenant.members.manage` | tenant | Assign a role to a member (also used in F-004 for removing members) |

### Invariants

- Every tenant has exactly one `quorum:admin` role, and at least one member holding it (after `TenantCreated` has been handled).
- A member has at most one role.
- Roles and assignments never cross tenants.
- Tenant roles only contain tenant-wide permissions.

## Platform admin

Kept as small as possible: one fixed role, three permissions, no tables.

| | |
|---|---|
| **Role** | `platform:admin`, the only platform-wide role. Defined in code; not editable. |
| **Permissions** | Every platform-wide code: `platform.tenants.create`, `platform.tenants.update`, `platform.tenants.delete` (used by F-004) |
| **Who holds it** | The user IDs listed in configuration, `PlatformAdmins:UserIds` (Parameter Store in AWS, `appsettings.Local.json` locally). Changing it means changing configuration and restarting. |
| **Check** | `[HasPlatformPermission("platform.tenants.delete")]` on platform endpoints. The handler reads `sub` from the token and asks `IPermissionFacade.HasPlatformPermissionAsync(userId, code)`: granted if the user is a configured platform admin. |

- Platform endpoints live under `/api/v1/platform/...` and never use a `{tenantId}` route parameter, so the membership middleware doesn't apply (F-002).
- `platform:admin` gives **no** access inside tenants: a platform admin who isn't a member still gets `404` on `/tenants/{tenantId}/...`.
- Tenant roles can't contain platform codes (`400`), so there's no way to gain platform permissions through a tenant.

## Backend

**API (paths to confirm):**

| Method | Path | Guard | Request | Response | Errors |
|---|---|---|---|---|---|
| GET | `/api/v1/tenants/{tenantId}/me/permissions` | member | | `200 { role, permissions: [codes] }` | `401`, `404` |
| GET | `/api/v1/tenants/{tenantId}/permissions` | `tenant.roles.read` | | `200 [{ code, description }]` (tenant-wide only) | `403`, `404` |
| GET | `/api/v1/tenants/{tenantId}/roles` | `tenant.roles.read` | | `200 [{ id, name, isSystem, permissions }]` | `403`, `404` |
| POST | `/api/v1/tenants/{tenantId}/roles` | `tenant.roles.create` | `{ name, permissions }` | `201` + role | `400`, `403`, `404`, `409` name taken |
| PUT | `/api/v1/tenants/{tenantId}/roles/{roleId}` | `tenant.roles.update` | `{ name, permissions }` | `200` + role | `400`, `403`, `404`, `409` system role or name taken |
| DELETE | `/api/v1/tenants/{tenantId}/roles/{roleId}` | `tenant.roles.delete` | | `204` | `403`, `404`, `409` system role or in use |
| PUT | `/api/v1/tenants/{tenantId}/members/{userId}/role` | `tenant.members.manage` | `{ roleId }` | `204` | `400`, `403`, `404`, `409` last `quorum:admin` |

**Roles belong to the route's tenant:** every endpoint that takes a `roleId` (`PUT`/`DELETE …/roles/{roleId}`, and `{ roleId }` in `PUT …/members/{userId}/role`) loads the role with `id = roleId AND tenant_id = {tenantId}`. If it isn't found, the response is `404`, so a role from another tenant looks the same as one that doesn't exist.

**Checking a permission inside Identity:** controllers carry `[HasPermission("…")]`. The handler reads `sub` from the token and `{tenantId}` from the route, and asks `IPermissionFacade` → `IPermissionService` whether that member's role grants the permission. No cache: one query per check (see [architecture: Authorization](../../architecture.md#authorization)).

**Checking a permission from a Quorum service** (decision 3): on every request, the service forwards the user's access token to `GET /api/v1/tenants/{tenantId}/me/permissions` and checks the returned codes. The same endpoint lets the SPA hide buttons the user can't use. There's no caching for now. Caching (Redis, cleared when roles or memberships change) comes later.

**Event handlers** (`Qpi.Permissions.Events`, each in one local transaction):

| Event | Handler |
|---|---|
| `TenantCreated { tenantId, adminUserId }` | If the tenant already has roles, stop (repeated event). Otherwise copy the default roles and their permissions into the tenant, and assign `quorum:admin` to `adminUserId` (the user who signed up, or the user a platform admin named, F-004). |
| `TenantDeleted { tenantId }` | Delete the tenant's assignments, roles and role permissions. |
| `MemberRemoved { tenantId, userId }` | Delete that member's assignment. |

**Facade check used by F-004:** "is this member the tenant's last `quorum:admin`?" (before removing a member).

**`GET …/me/permissions` for `quorum:admin`** returns the full list of tenant-wide codes, because the role has no rows in `role_permissions` (it implicitly has everything).

## Non-functional

- **No caching:** every `[HasPermission]` check and every Quorum request costs a database query (and, for Quorum, an HTTP call to Identity). Fine at pet-project scale; caching is the planned next step.
- **Lost `TenantCreated`:** the tenant has no roles, so its creator gets `403` everywhere. Accepted as very unlikely (in-memory events, F-001).

## Test plan

- **Unit:** effective permissions for a role; `quorum:admin` grants every tenant-wide permission, including a newly added one; reserved role name prefixes.
- **Integration (Testcontainers):**
  - `TenantCreated` → default roles copied, `adminUserId` is `quorum:admin`; handled twice → no duplicates;
  - a change to a role in tenant A doesn't affect tenant B;
  - a permission removed from a role → the next request is `403`;
  - assigning a new role replaces the old one;
  - editing or deleting `quorum:admin` → `409`; demoting the last `quorum:admin` → `409`; deleting a role in use → `409`;
  - a platform-wide code in a tenant role → `400`;
  - `GET /tenants/{id}/me/permissions` as a member → codes; as a non-member → `404`;
  - `TenantDeleted` and `MemberRemoved` clean up their rows.

## Decisions

| # | Question | Answer |
|---|---|---|
| 1 | Who defines permissions | Two scopes: **platform-wide** and **tenant-wide** permissions. Codes are defined by developers; tenants combine tenant-wide codes into roles. |
| 2 | Default roles | Agreed set, with prefixes: **`platform:`** for platform-wide roles, **`quorum:`** for tenant-wide roles (`quorum:admin`, `quorum:editor`, `quorum:viewer`) |
| 3 | How Quorum services check permissions | **A request to Identity on every request** for now; caching later |
| 4 | Freshness | **Instant**, no caching for now |
| 5 | Several roles per member | **No**, one role per member. Out of scope; maybe a later feature. |
| 6 | Who edits roles | Any role holding **`tenant.roles.create` / `read` / `update` / `delete`** |
| 7 | Audit history | Out of scope |
| 8 | Per-tenant matrix | Created when `TenantCreated` arrives; `adminUserId` gets `quorum:admin` (decided in F-001/F-004) |
| 9 | Platform scope | Only `platform:admin` can create, rename and delete tenants. One fixed role with the `platform.tenants.*` permissions, held by user IDs from configuration. |

## Open questions

None left in this spec. Two things are recorded above as proposals rather than questions; say if either is wrong:
- `quorum:admin` is a fixed system role (not editable, always has every tenant-wide permission), so a tenant can never lock itself out.
- Quorum services forward the user's token to `GET /tenants/{tenantId}/me/permissions`, rather than authenticating as themselves.
