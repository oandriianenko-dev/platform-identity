# platform-identity

The company platform's sign-in and tenant service. Every product, Quorum included, signs users in through its API and asks it whether a user may act in a tenant.

## Part of the Quorum ecosystem

This repo is one of 10 repos that together make up **Quorum**, a multi-tenant questionnaire platform. It's a pet project for practising CI/CD on AWS (ECS and EKS), RabbitMQ, Redis, and mixed SQL (PostgreSQL) and NoSQL (MongoDB) storage.

**The story:** Quorum is one product inside a larger company platform. The platform (`platform-*` repos) owns sign-in, tenants and subscriptions, and opens Quorum from an app tile. Inside Quorum, tenants build questionnaires in the Builder, publish frozen versions, collect anonymous responses through the Runner, and read results in Analytics.

| Repo | Group | Role |
|---|---|---|
| `platform-identity` **← this repo** | Platform | Sign-in API (JWT access and refresh tokens), tenants, memberships, roles and permissions (.NET, PostgreSQL) |
| `platform-portal` | Platform | App launcher with product tiles, tenant administration (Angular) |
| `quorum-builder` | Quorum | Folders, draft questionnaires with nested blocks, publishing versions (.NET, PostgreSQL) |
| `quorum-app` | Quorum | Staff web app: builder, distribution, results (Angular) |
| `quorum-runner` | Quorum | Serves published surveys to respondents, collects responses (NestJS, MongoDB, Redis) |
| `quorum-runner-ui` | Quorum | Public respondent web app (Angular) |
| `quorum-analytics` | Quorum | Statistics, summaries and exports from responses (.NET, MongoDB) |
| `quorum-contracts` | Shared | Event schemas, snapshot/response formats, architecture conventions |
| `quorum-infra` | Shared | Local Docker Compose, Terraform for AWS (ECS and EKS), reusable CI workflows |
| `quorum-gitops` | Shared | Helm charts and ArgoCD apps: desired state of the EKS cluster |

**Rules every repo follows:**
- A service never reads another service's database. It calls that service's API, or keeps its own copy built from events.
- Services talk asynchronously through RabbitMQ events (`platform.events`, `quorum.events`). Schemas live in `quorum-contracts`. A contract change lands there first.
- The tenant always comes from the `{tenantId}` route parameter of tenant-scoped endpoints (`/api/v1/tenants/{tenantId}/...`), never from the request body or query string. The access token issued by `platform-identity` identifies only the user, and every request checks that the user is a member of that tenant and has the required permission.
- Every service is one Docker image, configured through environment variables, that runs the same locally (`quorum-infra/compose`), on ECS and on EKS.
- Repos are expected to be checked out side by side in one parent folder, so relative links like `../quorum-contracts/` work.

## What it does

- A **REST API** for sign-up, login, logout and token refresh. It has no pages of its own; the SPA renders every form.
- Issues **RS256-signed access tokens** that identify only the user. Other services validate them with the published JWKS.
- Manages **tenants, memberships, roles and each tenant's permission matrix**, and answers "what can this user do in this tenant?" on every request.
- Later: tells other services when a tenant changes (RabbitMQ).

**Implemented:** [F-001 sign-up](docs/features/F-001-user-registration.md), [F-002 authentication](docs/features/F-002-authentication.md), [F-003 refresh tokens](docs/features/F-003-refresh-tokens.md), [F-004 tenant management](docs/features/F-004-tenant-management.md), [F-005 permission matrix](docs/features/F-005-permission-matrix.md).

## Documentation

| Where | What |
|---|---|
| [`docs/architecture.md`](docs/architecture.md) | Every decision that applies to the whole repo: modules, layers, project and folder structure, dependency rules, events, authorization, migrations and seeding, testing, API documentation rules |
| [`docs/features/`](docs/features/) | One spec per feature: scope, acceptance criteria, API, data model, decisions |
| `/docs` on the running API | The API reference, generated from the code (see below) |

## Technologies

| Concern | Technology | Why | When |
|---|---|---|---|
| Runtime | .NET 10, ASP.NET Core | | Now |
| Users and sign-in | ASP.NET Core Identity (API-only), JWT (RS256), refresh tokens | | Now |
| Database | PostgreSQL, Entity Framework Core | The data is relational (users, tenants, memberships and roles reference each other), uniqueness is strict (one account per email, one membership per user and tenant), and security data gains nothing from a flexible schema | Now |
| Messaging | RabbitMQ | Other services keep their own copy of tenant data; Identity publishes an event when a tenant changes, without knowing who listens, and a service that's down catches up from its queue | Later (architecture Q8) |
| Cache | Redis | Login rate limiting shared by every instance; caching frequent checks such as tenant access | Later (architecture Q8) |
| Deployment | Docker on AWS ECS and EKS | The ecosystem rule: one image, configured through environment variables | Later |

## API documentation

**The API documentation must be created and kept up to date with every change to the API.** It's generated from XML doc comments in the code, and the build and tests fail if anything is undocumented; the rules are in [architecture.md, API documentation](docs/architecture.md#api-documentation).

Run the API and open **`/docs`** (for example `http://localhost:5100/docs`) for the interactive reference, or `/openapi/v1.json` for the raw OpenAPI document. Both are served in every environment except Production.

## Running locally

**Prerequisites:** .NET 10 SDK, PostgreSQL on `localhost:5432` (user `postgres`; its password goes in the connection string in `src/Qpi.Api/appsettings.Development.json`), and Docker for the tests (Testcontainers).

1. Create `src/Qpi.Api/appsettings.Local.json` (git-ignored) with an RSA signing key and the platform admins:

   ```json
   {
     "Jwt": { "SigningKeyPem": "-----BEGIN PRIVATE KEY-----\nMIIEv...\n-----END PRIVATE KEY-----" },
     "PlatformAdmins": { "UserIds": [] }
   }
   ```

   Generate the key with `openssl genrsa 2048` and paste the PEM as one JSON string, writing each line break as `\n`. Only its public half is ever published (`GET /.well-known/jwks.json`); the issuer and audience are in `appsettings.json`. Platform admins are user IDs: add yours after signing up.
2. Create or update the database: `dotnet run --project src/Qpi.MigrationsRunner`. It applies every module's migrations and seeds, then exits; the API never migrates at startup, so run it again after pulling new migrations. Details, and how to add a migration: [architecture.md, Migrations and seeding](docs/architecture.md#migrations-and-seeding).
3. Run the API: `dotnet run --project src/Qpi.Api`. Sign up with `POST /api/v1/auth/sign-up`, then get tokens with `POST /api/v1/auth/login`.
4. Run the tests: `dotnet test` (needs Docker running). How they're set up: [architecture.md, Testing](docs/architecture.md#testing).


Coding & Execution Rules:
• No Clarifying Questions: Never ask questions before writing code. If requirements are ambiguous, make the simplest, most standard assumption, state it in one bullet point at the top, and immediately output the code.
• Strict Scope: Only build what I explicitly ask for. Do not refactor surrounding code, add unrequested abstractions, or build extra error-handling/logging layers unless requested.
• Concise Output: Skip conversational filler, introductions, and summaries of what you just wrote. Output the minimal working code first. If there are optional next steps, list them in at most 2 short bullets at the very end—do not ask if I want you to do them.
