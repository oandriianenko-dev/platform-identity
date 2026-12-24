# F-003: Refresh tokens (platform-identity's part)

This spec covers **only this repo's part** of the feature. The overview across services lives in the parent GitHub issue.

| | |
|---|---|
| **Status** | Draft |
| **Parent issue** | TBD |
| **Other parts** | The SPA (keeps the refresh token in `localStorage`, renews the access token before it expires) |
| **Depends on** | F-002 |
| **Decisions** | [architecture.md](../../architecture.md): custom implementation, no OIDC library; [Decisions](#decisions) below |
| **Module** | Identity |

## Problem

> As a **logged-in user**, I want my session to continue without logging in again every few minutes, so that short-lived access tokens don't interrupt my work.

> As a **security-conscious platform**, I want a stolen refresh token to be detectable and revocable, so that a leak doesn't grant permanent access.

## Scope

**In scope:**
- A refresh token issued by `POST /login` alongside the access token (F-002).
- `POST /refresh`: exchange a refresh token for a new access token and a new refresh token.
- **Expiry:** each refresh token expires **7 days after it was created**.
- **Rotation:** every refresh returns a new refresh token, and the old one stops working.
- **Reuse detection:** if an already-used token comes back, every token in its family is revoked.
- Revocation on logout.

**Out of scope** (cut on purpose, may come later):
- **Password change.** When it's added, it must revoke all of the user's refresh tokens (decision 3).
- **Cleaning up old rows** (expired, consumed or revoked tokens). The table grows until a cleanup job is added.
- A "manage my active sessions" endpoint.
- How the SPA stores the token and coordinates tabs (the SPA's concern; requirements below).

## Acceptance criteria

1. **Given** a valid refresh token, **when** the client calls refresh, **then** it receives a new access token (10 minutes) and a new refresh token (7 days from now), and the old refresh token is no longer valid.
2. **Given** a refresh token that has already been used, **when** it is presented again, **then** the response is `401` and every token in its family is revoked, so the legitimate client must log in again too.
3. **Given** a refresh token whose `expires_at` has passed (7 days after it was created), **when** it is presented, **then** the response is `401` and the user must log in again.
4. **Given** a user logs out, **when** their refresh token is used afterwards, **then** the response is `401`.
5. **Given** two refresh requests with the same token arrive at the same time, **when** both are processed, **then** exactly one succeeds. (The other counts as reuse, see 2.)
6. **Given** a user is removed from a tenant, **when** they refresh, **then** refreshing still works (tokens carry no tenant), and access to that tenant is refused on the next tenant request instead (F-002).

## Domain model

#### RefreshToken (`Identity`, `identity.refresh_tokens`)

| Field | Type | Rules |
|---|---|---|
| `id` | uuid (v7) | Primary key |
| `user_id` | uuid | Required. References the user. |
| `token_hash` | text | Required, unique. The raw token is never stored. |
| `family_id` | uuid | Groups the rotation chain that started at one login, for reuse detection |
| `created_at` | timestamptz | Required |
| `expires_at` | timestamptz | Required: `created_at + 7 days` |
| `consumed_at` | timestamptz | Nullable: set when the token is exchanged |
| `revoked_at` | timestamptz | Nullable: set on logout or reuse detection |

### Invariants

- A refresh token can be used successfully at most once.
- Only a hash of the token is stored (SHA-256 of a 256-bit random value).
- A token is valid only if `consumed_at` and `revoked_at` are empty and `expires_at` is in the future.

### Session length

Because each new token gets its own 7 days, the session is **sliding**: a user who opens the app at least once a week stays logged in indefinitely. A user who's away for more than 7 days must log in again.

## Backend

| Method | Path | Auth | Request | Response | Errors |
|---|---|---|---|---|---|
| POST | `/api/v1/auth/refresh` | anonymous (the refresh token is the credential) | `{ refreshToken }` | `200 { accessToken, refreshToken, expiresIn }` | `400`, `401` |

**Refresh flow:** one local transaction:
1. Find the token by hash and lock the row (`SELECT … FOR UPDATE`), so two parallel refreshes with the same token can't both succeed.
2. If it was already consumed, revoke every token in its `family_id` and return `401`. If it's revoked or expired, return `401`.
3. Mark it consumed, insert the new token (same `family_id`, `expires_at = now + 7 days`), and return both tokens.

**Logout** (F-002) sets `revoked_at` on the token presented.

## Requirements for the SPA

Not built in this repo, but this API relies on them:
- **Storage:** the refresh token is kept in **`localStorage`** (decision 2), so it survives page reloads and is shared between tabs.
- **One refresh at a time across tabs.** Sharing `localStorage` doesn't stop two tabs from reading the same token and both refreshing before either saves the new one. With no grace period (decision 5), the second request counts as reuse and logs the user out everywhere. The SPA should make sure only one tab refreshes at a time, for example with the Web Locks API (`navigator.locks.request('refresh', …)`), and the other tabs pick up the new token from `localStorage`.

## Non-functional

- **XSS risk of `localStorage`:** any script running on the SPA's page can read `localStorage`. Unlike an `HttpOnly` cookie, the refresh token can be stolen by an XSS bug and used for up to 7 days. Accepted (decision 2). Mitigations:
  - **Rotation with reuse detection.** If an attacker uses a stolen token, the real client's next refresh is detected as reuse and the whole family is revoked.
  - **A strict Content-Security-Policy** on the SPA (no inline scripts, no third-party script hosts).
- **Table growth:** with no cleanup job yet, rows accumulate. That's fine at pet-project scale. `token_hash` is indexed, so lookups stay fast.

## Test plan

- **Unit:** token generation and hashing, validity rules (consumed, revoked, expired).
- **Integration (Testcontainers):**
  - rotation: old token refused after use, new token works, new `expires_at` = now + 7 days;
  - reuse of a consumed token → `401`, and every token in the family is revoked;
  - an expired token (fake clock) → `401`;
  - after logout, the token → `401`;
  - two concurrent refreshes with the same token → exactly one `200`.

## Decisions

| # | Question | Answer |
|---|---|---|
| 1 | Lifetime | Each refresh token expires **7 days after its creation**. Since every refresh creates a new token, active users stay logged in (sliding session). |
| 2 | Where the SPA keeps it | **`localStorage`**. The XSS risk is accepted, softened by reuse detection and a strict CSP. |
| 3 | Revoke on password change | **Yes**, but password change itself is out of scope for now |
| 4 | Tenant switching | Not related to refresh tokens: tokens carry no tenant (F-002) |
| 5 | Grace period for parallel refreshes | **None.** Tabs share `localStorage`; the SPA makes sure only one tab refreshes at a time. |
| 6 | Cleanup job for old tokens | Out of scope for now |

## Open questions

None left in this spec.
