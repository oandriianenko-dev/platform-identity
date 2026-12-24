# F-001: User sign-up (platform-identity's part)

This spec covers **only this repo's part** of the feature. The overview across services lives in the parent GitHub issue.

| | |
|---|---|
| **Status** | Draft |
| **Parent issue** | TBD |
| **Other parts** | The SPA that renders the sign-up form |
| **Depends on** | none: this is the first feature, and it also sets up the solution and the `qpi` database ([architecture](../../architecture.md)) |
| **Followed by** | [F-004](F-004-tenant-management.md): creating the tenant when `UserRegistered` arrives; [F-005](F-005-permission-matrix.md): creating the tenant's permission matrix and making the new user `quorum:admin` when `TenantCreated` arrives |
| **Decisions** | [architecture.md](../../architecture.md), [Decisions](#decisions) below |
| **Module** | Identity |

## Problem

> As a **new visitor**, I want to sign up with my email and a password, so that I get an account (and, through the follow-up flows, my own tenant to work in).

> As the **platform**, I want one account per email address, so that a person has one identity across every tenant they belong to.

## Scope

**In scope:**
- Self-service sign-up with email and password, through an API endpoint only.
- Creating the **user** in the Identity module.
- A required **tenant name** in the sign-up request, validated here and passed on in `UserRegistered` (the tenant itself is created in F-004).
- Publishing the in-memory event **`UserRegistered`** after the user is saved.
- Password hashing and the [password policy](#password-policy).
- Unique email, enforced by the database.
- Solution skeleton: host, facade and module projects, event plumbing, `qpi` database, first EF Core migrations.

**Out of scope** (cut on purpose, covered elsewhere or later):
- **What happens after `UserRegistered`.** The sign-up chain continues in separate flows, each with its own spec:
  1. Tenants handles `UserRegistered`: creates the tenant and the creator's membership, then publishes `TenantCreated` ([F-004](F-004-tenant-management.md)).
  2. Permissions handles `TenantCreated`: creates the tenant's permission matrix and gives the new user `quorum:admin` ([F-005](F-005-permission-matrix.md)).
- **Invitations:** signing up into an existing tenant (F-006, postponed).
- **Email confirmation** (F-007, postponed).
- **Logging in automatically after sign-up.** Sign-up returns `201`, and the SPA then calls `POST /login` (F-002).
- **A user with no tenant** (for example if an event was lost). Login still succeeds, and the SPA shows its own page when the user's tenant list is empty. That's not this API's concern.
- Profile fields beyond email and password, password reset, email change, account deletion, external logins.

## Acceptance criteria

1. **Given** an email that isn't registered, **when** a visitor signs up with a valid password, **then** the response is `201 { userId }`, the user exists, and the password is stored only as a hash.
2. **Given** a successful sign-up, **when** the user's transaction has committed, **then** exactly one `UserRegistered` event is published.
3. **Given** saving the user fails, **when** the request ends, **then** no `UserRegistered` event is published.
4. **Given** an email that is already registered (in any letter case), **when** a visitor signs up with it, **then** the response is `409` and no second account exists.
5. **Given** a password that breaks the [password policy](#password-policy), **when** a visitor signs up, **then** the response is `400` with a `problem+json` body listing every broken rule.
6. **Given** a missing or invalid `tenantName` (2–64 characters, Latin letters, digits, spaces and `- _ . & '` only; F-004), **when** a visitor signs up, **then** the response is `400`, and no user is created.
7. **Given** a `tenantName` whose slug is already taken, **when** a visitor signs up, **then** the response is `409` with a detailed "tenant name already taken" error, and no user is created (F-004).
8. **Given** an empty database, **when** `Qpi.MigrationsRunner` runs locally, **then** migrations create the module schemas in `qpi`. The API itself never migrates.

## Domain model

#### User (`Identity`, `identity.users`)

| Field | Type | Rules |
|---|---|---|
| `id` | uuid (v7) | Primary key |
| `email` | text | Required, max 254 characters, stored as entered |
| `normalized_email` | text | Required, unique. Trimmed and upper-cased, used for lookups. |
| `password_hash` | text | Required |
| `created_at` | timestamptz | Required, UTC |

Users are **global**: not owned by a tenant, so there is no `tenant_id`.

### Invariants

- One account per email, regardless of letter case.
- A user **without** a tenant is a valid state: briefly after sign-up, if an event was lost, and later after invitations (F-006) or removal from the last tenant (F-004).
- A plain-text password is never stored or logged.

## Password policy

Based on **OWASP** and **NIST SP 800-63B (revision 4)**, with two deliberate deviations from NIST: a 12-character minimum instead of 15, and no blocklist check (decisions 9 and 10).

| Rule | Value | Why |
|---|---|---|
| Minimum length | **12 characters** | OWASP's recommended minimum. NIST asks for 15 when the password is the only factor; 12 was chosen as the compromise. |
| Maximum length | **128 characters** | NIST requires at least 64. The cap stops very long inputs from being used to overload the hashing. |
| Composition rules | **None:** no "must contain a digit, upper case, symbol" | NIST forbids them. They push people towards predictable patterns (`Password1!`). |
| Allowed characters | Any printable ASCII, spaces and Unicode | Passphrases ("correct horse battery staple") are encouraged. Unicode is normalised (NFKC) before hashing. |
| Expiry | **None** | NIST: don't force periodic changes, only on evidence of compromise. |
| Hashing | **PBKDF2-HMAC-SHA512, 210,000 iterations** (`PasswordHasher<T>` with `IterationCount = 210_000`) | OWASP's recommended iteration count. ASP.NET Core's default is 100,000. |

ASP.NET Core Identity is used (architecture Q5), so its defaults must be overridden: `RequiredLength = 12`, and `RequireDigit`, `RequireLowercase`, `RequireUppercase` and `RequireNonAlphanumeric` all `false`.

## Backend

**API:**

| Method | Path | Auth | Request | Response | Errors |
|---|---|---|---|---|---|
| POST | `/api/v1/auth/sign-up` | anonymous | `{ email, password, tenantName }` | `201 { userId }` | `400` validation, `409` email taken or tenant name taken, `429` rate limit |

The response can't include a `tenantId`: the tenant is created later, by F-004's event handler.

**Flow:**

```
POST /api/v1/auth/sign-up
 └─ SignUpController (Qpi.Facade.Controllers)
     └─ IAccountFacade.SignUpAsync (Qpi.Facade.Services)
         ├─ ITenantNameService: is the tenant name (its slug) available?  → 409 if taken (F-004)
         │  maps SignUpRequest → SignUpParameters
         └─ ISignUpService (Qpi.Identity.Services)
              1. validate email and password, hash the password (outside any transaction)
              2. one local transaction: insert identity.users
              3. after commit: publish UserRegistered { userId, email, tenantName, registeredAt }
              4. return { userId }  → facade maps to SignUpResponse → 201
```

**Event published:** `UserRegistered { userId, email, tenantName, registeredAt }`, declared in `Qpi.Identity.Events.Contracts`. Identity doesn't store `tenantName`; it only passes it on to the Tenants module, which creates the tenant (F-004). It's in-process only, not a RabbitMQ contract, so it doesn't go to `quorum-contracts`. Its consumer is described in [F-004](F-004-tenant-management.md).

## Non-functional

- **Consistency:** the user is saved immediately. The tenant and permissions follow through events (F-004, F-005), normally within milliseconds.
- **Account enumeration:** returning `409` for a taken email lets anyone check whether an address is registered. That can't be hidden without email confirmation, because the endpoint has no other way to respond. It's accepted for now and limited by a rate limit; F-007 can switch to "always `202`, then email the result".
- **Rate limit:** on sign-up per IP (ASP.NET Core rate limiting middleware, in memory; Redis-backed later, architecture Q8).

## Test plan

- **Unit:** password policy (length limits, Unicode normalisation), email normalisation, facade mapping.
- **Integration (Testcontainers):**
  - sign-up → `201`, the user exists, and `UserRegistered` was published once;
  - a failed save publishes nothing;
  - a duplicate email in different letter case → `409`;
  - two concurrent sign-ups with the same email → exactly one succeeds.

## Decisions

| # | Question | Answer |
|---|---|---|
| 1 | One transaction across modules? | **No.** Each module commits its own data. Sign-up continues through **in-memory events**. |
| 2 | Tenant name at sign-up | **The user must enter it** (decided in F-004; no default name). It's sent in the sign-up request and passed on in `UserRegistered`. |
| 3 | Profile fields | None beyond email and password for now |
| 4 | Email confirmation | Later feature (F-007) |
| 5 | Response on success | `201` only; the SPA calls `POST /login` afterwards |
| 6 | Password policy | Industry defaults, documented above |
| 7 | User with no tenant | Login succeeds; the SPA asks for the user's tenants and shows its own page when there are none. Not this API's concern. |
| 8 | Permission matrix and the new user's role | **A permission matrix per tenant.** Tenant created → `TenantCreated` event → Permissions creates the tenant's matrix and gives the new user `quorum:admin`. Specified separately in F-004 and F-005. |
| 9 | Password minimum length | 12 characters (OWASP) |
| 10 | Breached or common password check | None for now |

## Open questions

None left in this spec.
