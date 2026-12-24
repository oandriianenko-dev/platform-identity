# F-004: Tenant management (platform-identity's part)

This spec covers **only this repo's part** of the feature. The overview across services lives in the parent GitHub issue.

| | |
|---|---|
| **Status** | Draft |
| **Parent issue** | TBD |
| **Other parts** | The SPA (tenant list, slug-based URLs, settings, member list, "no tenant" screen); Quorum services (react to tenant changes later, architecture Q8) |
| **Depends on** | F-001 (`UserRegistered` starts the first tenant); F-002 (tenant comes from the `{tenantId}` route parameter, checked per request) |
| **Followed by** | [F-005](F-005-permission-matrix.md): handles `TenantCreated` (creates the tenant's permission matrix, makes `adminUserId` its `quorum:admin`), `TenantDeleted` and `MemberRemoved`; also defines the `platform:admin` role and `[HasPlatformPermission]` |
| **Decisions** | [architecture.md](../../architecture.md), [Decisions](#decisions) below |
| **Module** | Tenants |

## Problem

> As a **new user**, I want my first tenant to be created from the name I chose at sign-up, so that I can start working straight away.

> As a **tenant admin**, I want to decide who belongs to my tenant, so that my team shares the same workspace.

> As a **platform admin**, I want to create, rename and delete tenants, so that the platform controls which workspaces exist.

> As a **user**, I want to belong to several tenants and switch between them using readable URLs, so that I can work for more than one organisation with one account.

## Scope

**In scope:**
- **First tenant at sign-up:** handling `UserRegistered`. The user **must enter a tenant name** at sign-up (F-001), which is checked for availability before the user is created.
- **More tenants:** created **only by platform admins** (`platform:admin`), through a platform endpoint. The platform admin names an existing user who becomes the new tenant's only member and `quorum:admin`.
- **Unique names and slugs:** every tenant gets a unique, URL-friendly slug generated from its name (`Tenant Brand One` → `tenant-brand-one`). A name whose slug is already taken is rejected with a clear error.
- Viewing a tenant (members). **Renaming** is done **only by platform admins**; it changes the slug, and old SPA links stop working.
- **Deleting a tenant** (hard delete): **only platform admins**, through a platform endpoint.
- **Tenant admins can't create, rename or delete tenants.** Inside a tenant they manage members and roles (F-005).
- **Memberships:** many-to-many between users and tenants. Listing a tenant's members, removing a member (by someone with the permission, never by the member themselves), and listing "my tenants".
- Every action is guarded by a **permission code**, not by a role name: tenant-wide codes inside a tenant (`quorum:admin` has them all), platform-wide codes on platform endpoints (held only by `platform:admin`, F-005).
- Publishing `TenantCreated`, `TenantDeleted` and `MemberRemoved` (in-memory events) for the Permissions module.

**Out of scope** (cut on purpose, may come later):
- **Roles and the permission matrix**, including assigning roles to members and the "at least one admin" rule: [F-005](F-005-permission-matrix.md).
- Listing all tenants, and any other platform admin tooling.
- **Leaving a tenant on your own.** Members can't leave; only someone with the permission can remove them.
- **Invitations** (F-006, postponed). Until then, every tenant has only its creator as a member.
- **A user with no tenant.** Losing the last membership doesn't delete the user. `GET /me/tenants` returns an empty list, and the SPA shows its own screen.
- Suspending and reactivating tenants.
- Tenant settings beyond the name: locale, time zone, branding.
- Product subscriptions and plans (architecture Q9).
- **Concurrency control on edits** (`ETag` / `If-Match`): the last write wins.

## Acceptance criteria

1. **Given** a sign-up with tenant name `Tenant Brand One` and no tenant with slug `tenant-brand-one`, **when** `UserRegistered` is handled, **then** a tenant named `Tenant Brand One` with slug `tenant-brand-one` exists, the user is its only member, and `TenantCreated` is published.
2. **Given** a tenant with slug `acme` already exists, **when** someone signs up with tenant name `ACME` (or `Acme!`, or anything else that produces the slug `acme`), **then** the response is `409` with a `problem+json` error saying the tenant name is already taken, and **no user is created**.
3. **Given** the same `UserRegistered` event is handled twice, **when** the second run happens, **then** no second tenant is created and no second `TenantCreated` is published.
4. **Given** a platform admin, **when** they create a tenant with `POST /api/v1/platform/tenants { name, adminEmail }` for an existing user, **then** the response is `201` with the new tenant, that user is its only member, and `TenantCreated` is published (so F-005 makes them `quorum:admin`). An unknown `adminEmail` → `400`.
5. **Given** any user who isn't a platform admin, **including a tenant's `quorum:admin`**, **when** they call a `/api/v1/platform/tenants` endpoint (create, rename or delete), **then** the response is `403`.
6. **Given** a tenant name with characters other than Latin letters, digits, spaces and the allowed punctuation (for example `Моя компанія`), **when** it's submitted (sign-up, create or rename), **then** the response is `400`.
7. **Given** a user in tenants A and B, **when** they call `GET /api/v1/me/tenants`, **then** they see both, with their IDs and slugs. A user with no tenant gets an empty list.
8. **Given** a platform admin, **when** they rename tenant A to an available name, **then** the name and the slug both change. If the new slug is taken, the response is `409`.
9. **Given** a platform admin, **when** they delete tenant A through `DELETE /api/v1/platform/tenants/A` (route parameter `{id}`), **then** the tenant and all its memberships are removed in one transaction, `TenantDeleted` is published, and any later `/tenants/A/...` call returns `404`.
10. **Given** a member is removed from a tenant, **when** they next call any `/tenants/{tenantId}/...` endpoint for it, **then** the response is `404`, even though their token is still valid (F-002).
11. **Given** a member without the needed permission, **when** they try to list members or remove a member, **then** the response is `403`.

## Domain model

#### Tenant (`Tenants`, `tenants.tenants`)

| Field | Type | Rules |
|---|---|---|
| `id` | uuid (v7) | Primary key |
| `name` | text | Required, trimmed, 2–64 characters, [allowed characters](#name-and-slug-rules) only |
| `slug` | text | Required, **unique** (across all tenants), 2–128 characters, regenerated from the name on every rename |
| `created_by` | uuid | The user who created it: the signed-up user for a sign-up tenant, the platform admin for a platform-created one. Also used to make `UserRegistered` handling idempotent. |
| `created_at` | timestamptz | Required |

#### Membership (`Tenants`, `tenants.memberships`)

| Field | Type | Rules |
|---|---|---|
| `tenant_id` | uuid | FK → tenants, **on delete cascade** |
| `user_id` | uuid | References the user by ID only (no cross-module FK) |
| `joined_at` | timestamptz | Required |
| | | Primary key (`tenant_id`, `user_id`) |

A membership's **roles** live in the Permissions module (F-005), linked by (`tenant_id`, `user_id`).

```mermaid
erDiagram
    TENANT ||--o{ MEMBERSHIP : has
    USER ||--o{ MEMBERSHIP : has
```

### Name and slug rules

| | Rule | Why |
|---|---|---|
| **Name length** | 2–64 characters after trimming | In line with common SaaS limits (Slack and GitHub organisation names are 21–50 characters, most SaaS products allow 50–64). |
| **Name characters** | Latin letters `A–Z a–z`, digits `0–9`, spaces, and `- _ . & '` | Non-Latin names are rejected (decision 7), so every name produces a readable slug. |
| **Slug** | Lower-case the name; replace every run of characters other than `a–z` and `0–9` with one `-`; trim `-` from both ends | `Tenant Brand One` → `tenant-brand-one`, `Acme & Co.` → `acme-co` |
| **Slug length** | 2–128 characters | Twice the name limit, so every valid name produces a slug that fits. |
| **Uniqueness** | Checked on the **slug**: two names that produce the same slug are the same name | `Acme`, `ACME` and `Acme!` can't coexist. |
| **Slug check** | If the generated slug is shorter than 2 characters, the name is rejected with `400` | Names made almost entirely of punctuation: `&&` → empty, `A.` → `a` |

### Invariants

- One membership per (user, tenant).
- Slugs are unique, and always match the current name.
- Deleting a tenant deletes all its memberships.
- A user is never deleted because they lost their last membership.

## Backend

**API (paths to confirm):**

| Method | Path | Guard | Request | Response | Errors |
|---|---|---|---|---|---|
| GET | `/api/v1/me/tenants` | logged in | | `200 [{ id, name, slug }]` (may be empty) | `401` |
| GET | `/api/v1/tenants/{tenantId}` | member | | `200 { id, name, slug, createdAt }` | `404` |
| POST | `/api/v1/platform/tenants` | `[HasPlatformPermission("platform.tenants.create")]` | `{ name, adminEmail }` | `201 { id, name, slug }` | `400`, `401`, `403`, `409` name taken |
| PUT | `/api/v1/platform/tenants/{id}` | `[HasPlatformPermission("platform.tenants.update")]` | `{ name }` | `200 { id, name, slug }` | `400`, `401`, `403`, `404`, `409` name taken |
| DELETE | `/api/v1/platform/tenants/{id}` | `[HasPlatformPermission("platform.tenants.delete")]` | | `204` | `401`, `403`, `404` |
| GET | `/api/v1/tenants/{tenantId}/members` | `[HasPermission("tenant.members.read")]` | | `200 [{ userId, email, joinedAt }]` | `403`, `404` |
| DELETE | `/api/v1/tenants/{tenantId}/members/{userId}` | `[HasPermission("tenant.members.manage")]` | | `204` | `403`, `404`, `409` last `quorum:admin` (F-005) |

- "Member" means the tenant membership middleware lets the request through (F-002). Non-members get `404`.
- **The SPA uses slugs, the API uses IDs.** The SPA shows URLs like `/tenant-brand-one/...` and finds the matching `id` in `GET /me/tenants`. The API routes always take `{tenantId}`.
- **Platform routes name their parameter `{id}`, not `{tenantId}`.** The membership middleware (F-002) only triggers on `{tenantId}`, so platform admins don't need to be members of the tenants they manage.
- A member can't delete their own membership: `DELETE …/members/{userId}` with your own `userId` is refused with `403`.

**Permission codes** used here (in `PermissionCodes`, `Qpi.Facade.Contracts`):
- **tenant-wide:** `tenant.members.read`, `tenant.members.manage` (`quorum:admin` has them; editable for other roles, F-005);
- **platform-wide:** `platform.tenants.create`, `platform.tenants.update`, `platform.tenants.delete` (only `platform:admin`, F-005).

**The facade composes modules** (architecture: only the facade sees module contracts):
- **Sign-up** (F-001): the facade first asks Tenants whether the tenant name is available (`409` if not), then calls Identity to create the user.
- **Member list:** user IDs from Tenants + emails from Identity.
- **Creating a tenant (platform):** the facade looks up `adminEmail` in Identity (`400` if unknown), checks the name in Tenants, then creates the tenant with that user as its only member.
- **Removing a member:** the facade first asks Permissions whether the member is the tenant's last `quorum:admin` (`409` if so), then removes the membership in Tenants.

None of these are single transactions. Each step commits on its own, so there are small race windows (see [Non-functional](#non-functional)).

**Events:**

| Event | Published by | When | Payload | Consumer |
|---|---|---|---|---|
| `UserRegistered` | Identity (F-001) | User created | `{ userId, email, tenantName, registeredAt }` | Tenants: creates the first tenant |
| `TenantCreated` | Tenants | After a tenant and its first membership are committed | `{ tenantId, adminUserId, createdAt }` | Permissions: creates the matrix, makes `adminUserId` its `quorum:admin` (F-005) |
| `TenantDeleted` | Tenants | After the delete is committed | `{ tenantId, deletedAt }` | Permissions: deletes the tenant's matrix and role assignments (F-005) |
| `MemberRemoved` | Tenants | After a membership is deleted | `{ tenantId, userId, removedAt }` | Permissions: deletes that member's role assignments (F-005) |

These are in-process events, declared in `Qpi.Tenants.Events.Contracts`. The `UserRegistered` handler lives in `Qpi.Tenants.Events`.

**`UserRegistered` handler:** one local transaction:
1. If a tenant with `created_by = userId` already exists, stop (repeated event).
2. Insert the tenant (name from the event, slug generated) and the creator's membership.
3. After commit, publish `TenantCreated`.

## Non-functional

- **Name taken between the check and the handler.** Sign-up checks the name, creates the user, and the tenant is created a moment later by the event handler. If someone else takes the same slug in between, the unique index makes the handler fail, and the user is left **with no tenant**. An admin of another tenant can invite them (F-006), or a platform admin can create a tenant for them. Accepted: very unlikely (decision 16).
- **Lost events** (delivery is at most once, architecture):
  - **`TenantCreated` lost:** the tenant exists but nobody holds any role. The creator is a member, so the middleware lets them in, but every `[HasPermission]` call returns `403`, and nothing repairs it automatically. Accepted as very unlikely (F-005).
  - **`TenantDeleted` or `MemberRemoved` lost:** leftover rows in Permissions. Harmless: IDs are never reused, and non-members are blocked by the membership middleware. But if the same user is added back to the same tenant later, their old roles would come back. **When invitations (F-006) are specified,** adding a membership must first clear any leftover role assignment.
- **Last-admin race:** two admins removing each other at the same moment could both pass the facade's check. Accepted for now.

## Test plan

- **Unit:** slug generation (spaces, punctuation, upper case, leading and trailing symbols); name validation (length, non-Latin characters rejected).
- **Integration (Testcontainers):**
  - `UserRegistered` → tenant + membership + `TenantCreated`; handled twice → one tenant, one event;
  - sign-up with a name whose slug exists → `409`, no user created;
  - `POST /platform/tenants` as a platform admin → `201`; as a tenant `quorum:admin` → `403`; with a taken name → `409`;
  - platform rename → new slug; rename to a taken name → `409`;
  - `GET /me/tenants` lists all of a user's tenants, and is empty for a user with none;
  - delete → tenant and memberships gone, `TenantDeleted` published, then `404`;
  - removing a member → their next `/tenants/{id}/...` call is `404`, and `MemberRemoved` is published; removing yourself → `403`.

## Decisions

| # | Question | Answer |
|---|---|---|
| 1 | Creating more tenants | **Only platform admins** (decision 15) |
| 2 | User with no tenant | Not deleted. The SPA shows its own screen when `GET /me/tenants` is empty. |
| 3 | Lifecycle | **Hard delete** for now, **by platform admins only**. Tenant admins can't delete tenants. Suspend and reactivate are out of scope. |
| 4 | Tenant settings | Out of scope for now |
| 5 | Slug | **Required, unique, URL-friendly**, generated from the name: lower case, words joined with `-` |
| 6 | Tenant name at sign-up | **The user must enter it** (no default name). The sign-up request has a `tenantName` field. |
| 7 | Slug already taken | The backend checks the name and returns a **detailed `409`** ("tenant name already taken"). No automatic numbering. |
| 8 | What the slug is for | A **user-friendly tenant name in the SPA's URLs**. API routes use `{tenantId}`. |
| 9 | Slug on rename | **Changes with the name**; old links stop working |
| 10 | Non-Latin names | **Not allowed**: names are limited to Latin letters, digits, spaces and basic punctuation |
| 11 | Leaving a tenant | Members **can't leave on their own** |
| 12 | Admin-only actions | Checked through **permission codes**, not role names |
| 13 | Name limits | Name 2–64 characters (industry standard); slug 2–128, twice the name limit |
| 14 | Platform-wide roles | Needed: `platform:admin` (defined in F-005) |
| 15 | Who manages tenants | **Only `platform:admin`** can create, rename and delete tenants (platform permissions `platform.tenants.create` / `update` / `delete`). Tenant admins manage members and roles only. |
| 16 | A user left with no tenant | They can't get back in on their own: an admin of another tenant invites them (F-006), or a platform admin creates a tenant for them. Accepted as very unlikely; this is a pet project. |

## Open questions

None left in this spec.
