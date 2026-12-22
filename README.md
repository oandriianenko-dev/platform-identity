# platform-identity

The company platform's sign-in and tenant service. Every product, Quorum included, redirects here to log in and checks tenant access here.

## Part of the Quorum ecosystem

This repo is one of 10 repos that together make up **Quorum**, a multi-tenant questionnaire platform. It's a pet project for practising CI/CD on AWS (ECS and EKS), RabbitMQ, Redis, and mixed SQL (PostgreSQL) and NoSQL (MongoDB) storage.

**The story:** Quorum is one product inside a larger company platform. The platform (`platform-*` repos) owns sign-in, tenants and subscriptions, and opens Quorum from an app tile. Inside Quorum, tenants build questionnaires in the Builder, publish frozen versions, collect anonymous responses through the Runner, and read results in Analytics.

| Repo | Group | Role |
|---|---|---|
| `platform-identity` **← this repo** | Platform | Sign-in pages, OIDC token server, tenants, memberships, subscriptions (.NET, PostgreSQL) |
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
- The tenant (`tenant_id`) always comes from the access token issued by `platform-identity`, never from the request.
- Every service is one Docker image, configured through environment variables, that runs the same locally (`quorum-infra/compose`), on ECS and on EKS.
- Repos are expected to be checked out side by side in one parent folder, so relative links like `../quorum-contracts/` work.

## What it does

- Hosts the company's **custom sign-in pages**: login, registration, password reset, choosing a tenant.
- **Issues access tokens** (OpenID Connect) that carry the user's tenant and roles. Every other service trusts these tokens.
- Manages **tenants, members, roles, product subscriptions and tenant settings**.
- Tells other services when a tenant or subscription changes.

## Intended technologies

| Concern | Technology |
|---|---|
| Runtime | .NET 10, ASP.NET Core |
| Users and sign-in | ASP.NET Core Identity, OpenIddict |
| Database | PostgreSQL |
| Messaging | RabbitMQ |
| Cache | Redis |
| Deployment | Docker on AWS ECS and EKS |

## Why PostgreSQL (SQL)

- **The data is relational by nature.** Users, tenants, memberships and subscriptions all reference each other, and foreign keys keep them consistent.
- **Strict uniqueness rules:** one account per email, one membership per user and tenant. The database enforces these with constraints.
- **Changes must succeed or fail together.** Registration creates a user, a tenant and a membership at once, which needs a transaction.
- **The schema is stable.** Security data benefits from a strict schema and gains nothing from a flexible one.

## Why RabbitMQ (queue)

- Other services keep their own copy of tenant status and subscriptions. When a tenant is suspended, deleted or changes plan, Identity **publishes an event**, and each service reacts on its own.
- Identity doesn't need to know who listens, and a service that's down catches up from its queue when it comes back.

## Why Redis (cache)

- **Rate limiting** of login attempts, shared across all instances of the service.
- **Caching** frequent lookups, such as tenant access checks requested by other services.
