# F-002: Authentication (platform-identity's part)

This spec covers **only this repo's part** of the feature. The overview across services lives in the parent GitHub issue.

| | |
|---|---|
| **Status** | Draft |
| **Parent issue** | TBD |
| **Other parts** | The SPA (login form, keeps tokens); Quorum APIs (check tokens) |
| **Depends on** | F-001 |
| **Decisions** | [architecture.md](../../architecture.md): pure API, `POST /login`, no OIDC; [Decisions](#decisions) below |
| **Module** | Identity |

## Problem

> As a **registered user**, I want to log in with my email and password, so that the SPA can call the platform and its products on my behalf.

> As a **platform API** (Quorum services included), I want to check a signed access token locally, so that I know who the caller is without calling Identity just to authenticate.

## Scope

**In scope:**
- `POST /login` with email and password, returning an access token (JWT) and a refresh token (F-003).
- An access token that identifies the **user only**: no tenant, no roles, no permissions.
- **Tenant-aware endpoints:** the tenant comes from a `{tenantId}` route parameter. A **tenant membership middleware** checks membership on every such request (see [Tenant in the route](#tenant-in-the-route)).
- Signing with **RS256**, and publishing the public keys (JWKS) so other services can check tokens.
- Logout (revokes the refresh token, F-003).
- Lockout: **5 failed attempts within an hour → locked for 1 hour**, answered with `423 Locked`.

**Out of scope** (cut on purpose, may come later):
- Multi-factor authentication, external logins, password reset.
- Redis-based lockout and rate limiting (added later, architecture Q8).
- Signing-key rotation without a deploy.
- "My tenants" and what the SPA shows when there are none (F-004 and the SPA).

## Acceptance criteria

1. **Given** a registered user, **when** they call `POST /login` with the right password, **then** they receive an access token (valid 10 minutes) and a refresh token (valid 7 days).
2. **Given** a wrong password or an unknown email, **when** a user logs in, **then** the response is the same generic `401` in both cases.
3. **Given** an access token, **when** another service checks it with Identity's published public key, **then** it can validate the signature, issuer, audience and expiry with no call to Identity.
4. **Given** a user who belongs to tenants A and B, **when** they call `/tenants/A/...` and then `/tenants/B/...` with the **same** access token, **then** both succeed (if they have the needed permission in each). No new token is needed to switch tenants.
5. **Given** a user who is **not a member** of tenant C, **when** they call any `/tenants/C/...` endpoint, **then** the response is `404`, whether or not tenant C exists.
6. **Given** a member of tenant A **without** the permission an endpoint requires, **when** they call it, **then** the response is `403`.
7. **Given** an anonymous request (no valid token) to a `/tenants/{tenantId}/...` endpoint, **when** it arrives, **then** the response is `401`, and the membership check doesn't run.
8. **Given** 5 failed login attempts for one account, each within an hour of the previous one, **when** the user tries again during the lockout hour, **then** the response is `423 Locked`, even with the right password. After the hour, they can log in again.
9. **Given** a failed attempt more than an hour after the previous one, **when** it's counted, **then** the counter starts again from 1.
10. **Given** the private signing key, **when** looking at the repo, logs or the JWKS endpoint, **then** it's never visible; only the public key is published.

## Domain model

No new tables for access tokens: they are stateless JWTs. Refresh tokens are in F-003.

**Lockout** uses fields on the user (`identity.users`), not Redis:

| Field | Type | Rules |
|---|---|---|
| `access_failed_count` | int | Failed attempts in the current window. Reset to 0 on a successful login. |
| `last_failed_at` | timestamptz, nullable | Time of the most recent failed attempt |
| `lockout_end` | timestamptz, nullable | Login refused (`423`) until this time |

**Rules:**
- On a failed attempt: if `last_failed_at` is more than 1 hour ago (or empty), set `access_failed_count = 1`; otherwise add 1. Set `last_failed_at = now`.
- When `access_failed_count` reaches 5: set `lockout_end = now + 1 hour` and reset the count.
- On a successful login: reset `access_failed_count` and `last_failed_at`.

ASP.NET Core Identity's built-in lockout (architecture Q5) doesn't support the one-hour reset window, so it's configured with `MaxFailedAccessAttempts = 5` and `DefaultLockoutTimeSpan = 1 hour`, and the window reset is a small addition around it.

## Tenant in the route

- Tenant-scoped endpoints have the tenant in the path: `/api/v1/tenants/{tenantId}/...`.
- **The token says who you are; the route says which tenant you're acting in.**
- Switching tenants in the SPA just means calling different URLs with the same token.
- A user removed from a tenant loses access on their **next request**, without waiting for their token to expire.

**Tenant membership middleware** (decided):

```
UseRouting()                 ← route values ({tenantId}) are known from here on
UseAuthentication()          ← the user (sub) is known from here on
UseTenantMembership()        ← this middleware: not a member → 404
UseAuthorization()           ← [HasPermission] → 403
```

1. If the matched endpoint has no `{tenantId}` route parameter, it passes the request on. **Convention:** only tenant-scoped endpoints use the name `{tenantId}`. Platform endpoints that act on a tenant (for example `DELETE /api/v1/platform/tenants/{id}`, F-004) use another name, so the membership check doesn't apply to them.
2. If the request isn't authenticated, it passes the request on, so authorization returns `401`.
3. Otherwise it asks whether user `sub` is a member of `{tenantId}` through `ITenantFacade` (the facade calls the Tenants module; no caching for now).
4. If the user isn't a member, it returns **`404`**, the same response as for a tenant that doesn't exist, so nobody can probe which tenant IDs exist.
5. If the user is a member, the request continues to `[HasPermission]`, which returns **`403`** if the permission is missing.

It lives in `Qpi.Facade.Controllers` (it only knows facade interfaces) and is added in `Program.cs` with `app.UseTenantMembership()`.

## Backend

**API (paths to confirm):**

| Method | Path | Auth | Request | Response | Errors |
|---|---|---|---|---|---|
| POST | `/api/v1/auth/login` | anonymous | `{ email, password }` | `200 { accessToken, refreshToken, expiresIn }` | `400`, `401`, `423` locked out |
| POST | `/api/v1/auth/logout` | access token | `{ refreshToken }` | `204` | `401` |
| GET | `/.well-known/jwks.json` | anonymous | | Public signing keys (JWKS) | |

**Access token claims:** `sub` (user ID), `iss`, `aud`, `exp`, `iat`, `jti`. **No** `tenant_id`, roles or permissions.

**Lifetimes:** access token **10 minutes**, refresh token **7 days** (F-003).

**Signing key:**

| Environment | Source |
|---|---|
| AWS | An RSA private key (PEM) stored as a `SecureString` in **AWS Systems Manager Parameter Store**, loaded at startup |
| Local | A generated RSA private key (PEM) in **`appsettings.Local.json`**, which is git-ignored and never committed |

RS256 needs an RSA key pair, not a random string: generate the private key once (for example `openssl genrsa 2048`) and paste the PEM into `appsettings.Local.json`. The public key is derived from the private key and published in JWKS with a `kid`. Changing the key means updating the parameter and redeploying; tokens signed with the old key stop working (users log in again).

## Non-functional

- **Security:** RS256; the private key is never committed and never logged.
- **Account enumeration through `423`:** `423 Locked` is only returned for existing accounts, so it reveals that the account exists and is locked. Accepted (decision 9). The generic `401` still hides which emails exist for normal failures.
- **Lockout as a weapon:** anyone who knows an email can lock that account for an hour by guessing wrong 5 times. Accepted for now; the Redis rate limiting planned later (per IP) can soften it.
- **Load:** every tenant-scoped request costs a membership check (middleware) and a permission check (`[HasPermission]`). There's no caching for now, so each is a database query (F-005). Caching with Redis comes later.

## Test plan

- **Unit:** claim building (no tenant, no roles), token lifetimes, lockout window rules (reset after an hour, lock at 5).
- **Integration (Testcontainers):**
  - log in, then validate the token with the JWKS public key;
  - same generic `401` for an unknown email and for a wrong password;
  - 5 failures within an hour → `423`; a correct password during the lockout → `423`; login works after `lockout_end`;
  - 4 failures, wait more than an hour (fake clock), 1 failure → not locked, count is 1;
  - one token works for `/tenants/A/...` and `/tenants/B/...`;
  - `/tenants/C/...` for a non-member → `404`, the same as for a random tenant ID;
  - a member without the permission → `403`; no token → `401`;
  - after removal from tenant A, the next `/tenants/A/...` call → `404`.

## Decisions

| # | Question | Answer |
|---|---|---|
| 1 | Tenant in the token? | **No.** Endpoints are tenant-aware through a `{tenantId}` route parameter, so a tenant claim would be redundant. |
| 2 | Switching tenants | On the fly, with the same token. Each request is checked against the route's `{tenantId}` and the user's permissions there. |
| 3 | Roles in the token? | **No.** They're validated through a separate service call. |
| 4 | Signing | **RS256**, with a published JWKS endpoint |
| 5 | Lockout storage | Lockout fields on the user for now (Redis later) |
| 6 | Lifetimes | Access token **10 minutes**, refresh token **7 days** |
| 7 | Platform convention | Updated everywhere: the tenant comes from the route and is checked on every request |
| 8 | Signing key source | AWS Systems Manager Parameter Store in the cloud; a generated key in local configuration |
| 9 | Response when locked out | `423 Locked` |
| 10 | Not a member vs. no permission | Not a member of the tenant → `404`. Member without the permission → `403`. |
| 11 | Membership check | A middleware: if the endpoint has a `{tenantId}` route parameter, it checks that the current user belongs to that tenant |
| 12 | Lockout window | `last_failed_at`: the count resets when the previous failure is more than an hour old. 5 failures within the window → locked for 1 hour. |
| 13 | Where secrets live in the cloud | **AWS Systems Manager Parameter Store, `SecureString`** (free for standard parameters), instead of Secrets Manager |
| 14 | Local signing key | A generated RSA key in a git-ignored `appsettings.Local.json` |

## Open questions

None left in this spec.
