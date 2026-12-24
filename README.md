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
- Tells other services when a tenant changes.

## Intended technologies

| Concern | Technology |
|---|---|
| Runtime | .NET 10, ASP.NET Core |
| Users and sign-in | ASP.NET Core Identity (API-only), JWT (RS256), refresh tokens |
| Data access | Entity Framework Core |
| Database | PostgreSQL |
| Messaging | RabbitMQ |
| Cache | Redis |
| Deployment | Docker on AWS ECS and EKS |

## Why PostgreSQL (SQL)

- **The data is relational by nature.** Users, tenants, memberships and roles all reference each other, and foreign keys keep them consistent.
- **Strict uniqueness rules:** one account per email, one membership per user and tenant. The database enforces these with constraints.
- **Changes must succeed or fail together.** Each module commits its own data in one transaction (for example, a user with their credentials, or a tenant with its first membership). Steps that span modules are chained through events.
- **The schema is stable.** Security data benefits from a strict schema and gains nothing from a flexible one.

## Why RabbitMQ (queue)

- Other services keep their own copy of tenant data. When a tenant changes or is deleted, Identity **publishes an event**, and each service reacts on its own.
- Identity doesn't need to know who listens, and a service that's down catches up from its queue when it comes back.

## Why Redis (cache)

- **Rate limiting** of login attempts, shared across all instances of the service.
- **Caching** frequent lookups, such as tenant access checks requested by other services.


Coding & Execution Rules:
• No Clarifying Questions: Never ask questions before writing code. If requirements are ambiguous, make the simplest, most standard assumption, state it in one bullet point at the top, and immediately output the code.
• Strict Scope: Only build what I explicitly ask for. Do not refactor surrounding code, add unrequested abstractions, or build extra error-handling/logging layers unless requested.
• Concise Output: Skip conversational filler, introductions, and summaries of what you just wrote. Output the minimal working code first. If there are optional next steps, list them in at most 2 short bullets at the very end—do not ask if I want you to do them.

## API documentation

**The API documentation must be created and kept up to date with every change to the API.** It's generated from the code, so documenting the code is documenting the API:

- **See it:** run the API and open **`/docs`** (for example `http://localhost:5100/docs`) for the interactive reference, or `/openapi/v1.json` for the raw OpenAPI document. Both are served in every environment except Production.
- **Every endpoint** (controllers in `Qpi.Facade.Controllers`) has XML doc comments: `<summary>`, `<remarks>` where useful, `<param>` for each parameter, and one `<response code="...">` for each status code it can return, plus a matching `[ProducesResponseType]`.
- **Every DTO and property** (`Qpi.Facade.Contracts`) has a `<summary>` and a `<param>` per property, including its rules (lengths, allowed values) and when it can be `null`.
- **Every error** an endpoint returns is listed with its status code and what causes it. Responses that come from the pipeline (`401` no token, `404` not a member of `{tenantId}`, `403` missing permission, `429` rate limit) are added automatically by `src/Qpi.Api/OpenApiSetup.cs`.
- **It's enforced:** the two facade projects build with `GenerateDocumentationFile`, so an undocumented public type or member fails the build, and `ApiDocsTests` fail if any operation, response, parameter or DTO property in the generated document has no description.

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
2. Create or update the database: `dotnet run --project src/Qpi.MigrationsRunner`. It applies every module's migrations to `qpi` (creating it if needed) and seeds the permission catalogue, then exits. The API never migrates at startup, so run this after pulling new migrations.
3. Run the API: `dotnet run --project src/Qpi.Api`. Sign up with `POST /api/v1/auth/sign-up`, then get tokens with `POST /api/v1/auth/login`.
4. Run the tests: `dotnet test` (needs Docker running).

**Adding a migration** (one DbContext per module, for example Tenants):

```
dotnet tool restore
dotnet ef migrations add <Name> -p src/Tenants/Qpi.Tenants.DataAccess -s src/Qpi.Api -c TenantsDbContext -o Migrations
```
