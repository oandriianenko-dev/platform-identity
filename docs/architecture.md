# platform-identity: architecture

The decisions that apply to every feature in this repo. Feature specs in [features/](features/) assume these and only describe their own part.

Sources: `instructions.md` and the developer's answers to the first round of questions. Anything marked **Proposed** is a suggestion still waiting for confirmation. Anything marked **Open** is listed under [Open questions](#open-questions).

## Decisions

| Concern | Decision |
|---|---|
| Runtime | .NET 10, ASP.NET Core |
| Shape | **Pure REST API.** No Razor pages and no server-rendered UI. A separate SPA renders sign-up, sign-in and everything else. |
| Sign-in | `POST /login` with email and password returns an access token and a refresh token. There is no OIDC redirect flow. |
| Data access | Entity Framework Core |
| Users and passwords | ASP.NET Core Identity in API-only mode (Q5) |
| Database | PostgreSQL, database **`qpi`** (Quorum Platform Identity), always lower case |
| Local database | Local Postgres with the default username and password |
| Architecture | Modular monolith: one vertical slice per domain module, with horizontal projects inside each slice (see below) |
| Users and tenants | Many-to-many: a user can belong to many tenants, and a tenant has many users |
| Sign-up | Self-service. Signing up creates the user **and** their own tenant (through events), and the user becomes that tenant's **`quorum:admin`**. |
| Roles and permissions | **Tenant-wide:** every tenant gets its own copy of the default roles (`quorum:admin`, `quorum:editor`, `quorum:viewer`) and can add roles. **Platform-wide:** one fixed role, `platform:admin`, the only one that can create, rename and delete tenants (F-004, F-005). |
| Permission checks | Permissions are **not** in the token. They are checked on every request against the current data. |
| Tenant context | **From the route, not the token.** Tenant-scoped endpoints take `{tenantId}` in the path; the token identifies only the user. Membership and permissions are checked on every request (F-002). |

## Modules

There is one module per domain. Each module owns its own Postgres schema inside `qpi`. Three modules, as decided in F-001.

| Module | Schema | Owns | Features |
|---|---|---|---|
| **Identity** | `identity` | Users, credentials, sign-up, login, access and refresh tokens | [F-001](features/F-001-user-registration.md), [F-002](features/F-002-authentication.md), [F-003](features/F-003-refresh-tokens.md) |
| **Tenants** | `tenants` | Tenants, memberships (user ↔ tenant) | [F-004](features/F-004-tenant-management.md) |
| **Permissions** | `permissions` | Permissions, roles, the permission matrix, permission checks | [F-005](features/F-005-permission-matrix.md) |

## Layers

```
HTTP ─► Qpi.Api (host) ─► Facade.Controllers ─► Facade.Services ─► Domain modules (Identity, Tenants, Permissions)
                          [HasPermission]       (via Facade.Contracts)      │  ▲
                                                                            └──┘ in-memory events between modules
```

- **Domain modules are inner modules and stay isolated from each other.** Controllers never call them directly, and no domain module references another module's `.Contracts`. Only `Qpi.Facade.Services` sees module contracts, and it does all composition across modules.
- **The Facade** (Facade pattern) is the only way HTTP reaches the modules. It has three projects:
  - `Qpi.Facade.Contracts` holds facade interfaces and API request/response models;
  - `Qpi.Facade.Services` implements them on top of the modules;
  - `Qpi.Facade.Controllers` holds the ASP.NET Core controllers, which use only `Facade.Contracts`;
  - `Qpi.Facade.DI` holds `AddFacade()`.
- **Permissions are checked on controllers** with attributes (`[HasPermission(...)]`), before any facade code runs. See [Authorization](#authorization).
- **`Qpi.Api` is only the host:** `Program.cs`, middleware, authentication setup, and registering the modules and the facade.

## Project structure

Each domain module has up to six projects:

| Project | Contains |
|---|---|
| **`<Module>.Contracts`** | Service interfaces, DTOs, result DTOs, and the parameter objects the services take. The Facade and other modules may reference it. |
| **`<Module>.Services`** | Service implementations: business logic. Services inject the DbContext and make the database changes. |
| **`<Module>.DataAccess`** | The module's DbContext, entities, EF configurations and migrations, for its own schema. All modules use the same connection string (one `qpi` database); the project exists to separate concerns. |
| **`<Module>.Events.Contracts`** | The events this module **publishes** (for example `UserRegistered` in `Qpi.Identity.Events.Contracts`). Other modules may reference it. |
| **`<Module>.Events`** | **Event handlers:** services that react to events (this module's own or other modules') and perform business logic. Each one implements `IEventHandler<TEvent>` and `IDomainEventsHandler`, for example `UserRegisteredHandler` in `Qpi.Tenants.Events`. |
| **`<Module>.DI`** | One extension method that registers the whole module in DI, including its event handlers, for example `services.AddIdentityModule(configuration)`. |

**A module with no events skips `.Events.Contracts` and `.Events`.** It adds them when it first publishes or handles an event.

**Folders inside a project.** A project's root holds only its main types (a test project's root holds only `AssemblyInfo.cs`): service interfaces in `.Contracts`, service implementations in `.Services` (and facades in `Qpi.Facade.Services`), event handlers in `.Events`, controllers in `Qpi.Facade.Controllers`, the DbContext in `.DataAccess`, and the `Add…()` extension in `.DI`. Everything else goes in a folder named after its role, one type per file, with the namespace following the folder:

| Folder | Holds | Used in |
|---|---|---|
| `Models/` | DTOs, parameters, results, API requests and responses | `.Contracts`, `Qpi.Facade.Contracts` |
| `Exceptions/` | Exceptions (and their error enums) | `.Contracts`, `Qpi.Facade.Contracts` |
| `Permissions/` | `PermissionCodes` and the catalogue types | `Qpi.Facade.Contracts` |
| `Rules/` | Pure business rules with no I/O (`LockoutRules`, `RoleRules`, `TenantNameRules`) | `.Services` |
| `Settings/` | Options classes bound from configuration (`JwtOptions`, `PlatformAdminsOptions`) | `.Services` |
| `Tokens/`, `AspNetIdentity/` | Token issuing; ASP.NET Core Identity plug-ins (password hasher, validator, normalizer) | `Qpi.Identity.Services` |
| `Entities/`, `Configurations/` | EF entities and their `IEntityTypeConfiguration`s | `.DataAccess` |
| `Design/` | The design-time DbContext factory for `dotnet ef` | `.DataAccess` |
| `Startup/` | Steps that prepare data before the app runs (the permission catalogue sync), called by `Qpi.MigrationsRunner` | `Qpi.Facade.Services` |
| `Defaults/` | Seed data such as the default roles | `.Events` |
| `Authorization/`, `RateLimiting/` | Pipeline pieces: permission attributes, handlers, middleware; rate-limit policy names | `Qpi.Facade.Controllers` |
| `Setup/` | Host configuration classes (JWT validation, OpenAPI) | `Qpi.Api` |
| `Unit/` | Tests of pure logic: no host, no database | `.Tests` |
| `Integration/` | Tests through the real API on a Testcontainers database (`QpiApiFactory`) | `.Tests` |
| `Fakes/` | Test doubles standing in for another module's contract | `.Tests` |
| `Support/` | Test helpers: API factory subclasses, event recorders, assertion helpers | `.Tests` |

A new kind of helper gets a new folder named after its role; it doesn't go in the project root.

**Facade projects:**

| Project | Contains |
|---|---|
| **`Qpi.Facade.Contracts`** | Facade interfaces (`IAccountFacade`, `ITenantFacade`, `IPermissionFacade`), API request and response models, `PermissionCodes` (the permission code constants used by `[HasPermission]`) |
| **`Qpi.Facade.Services`** | Facade implementations: map requests to module parameters, call module services, map results to responses. Mapping is **hand-written**. |
| **`Qpi.Facade.Controllers`** | ASP.NET Core controllers, the `HasPermission` attribute and the authorization handler behind it |
| **`Qpi.Facade.DI`** | `AddFacade()`: registers the facade services and the permission authorization (policy provider, handler) |

**Shared projects:**

| Project | Contains |
|---|---|
| **`Qpi.Events.Contracts`** | `IEvent`, `IEventHandler<TEvent>`, the `IDomainEventsHandler` marker, `IEventPublisher` |
| **`Qpi.Events`** | The in-memory dispatcher (`Channel<T>` + `BackgroundService`), and registering every `IDomainEventsHandler` found in a module's assembly |

```
platform-identity/
├── src/
│   ├── Qpi.Api/                         host only: Program.cs, middleware, JWT setup, registrations
│   ├── Qpi.MigrationsRunner/            console app: applies every module's migrations, then seeds (the API never migrates)
│   ├── Facade/
│   │   ├── Qpi.Facade.Contracts/        IAccountFacade, ITenantFacade, IPermissionFacade; request/response models; PermissionCodes
│   │   ├── Qpi.Facade.Services/         facade implementations
│   │   ├── Qpi.Facade.Controllers/      controllers, [HasPermission], authorization handler
│   │   ├── Qpi.Facade.DI/               AddFacade()
│   │   └── Qpi.Facade.Tests/            pipeline tests (membership middleware, permissions)
│   ├── Identity/
│   │   ├── Qpi.Identity.Contracts/
│   │   ├── Qpi.Identity.Services/
│   │   ├── Qpi.Identity.DataAccess/
│   │   ├── Qpi.Identity.Events.Contracts/   UserRegistered
│   │   ├── Qpi.Identity.DI/                 (no .Events: Identity handles no events)
│   │   └── Qpi.Identity.Tests/
│   ├── Tenants/
│   │   ├── Qpi.Tenants.Contracts/
│   │   ├── Qpi.Tenants.Services/
│   │   ├── Qpi.Tenants.DataAccess/
│   │   ├── Qpi.Tenants.Events.Contracts/    TenantCreated, TenantDeleted, MemberRemoved
│   │   ├── Qpi.Tenants.Events/              handles UserRegistered
│   │   ├── Qpi.Tenants.DI/
│   │   └── Qpi.Tenants.Tests/
│   ├── Permissions/
│   │   ├── Qpi.Permissions.Contracts/
│   │   ├── Qpi.Permissions.Services/
│   │   ├── Qpi.Permissions.DataAccess/
│   │   ├── Qpi.Permissions.Events/          handles TenantCreated, TenantDeleted, MemberRemoved
│   │   ├── Qpi.Permissions.DI/              (no .Events.Contracts: publishes nothing)
│   │   └── Qpi.Permissions.Tests/
│   ├── Qpi.Events.Contracts/
│   ├── Qpi.Events/
│   ├── Qpi.Tests.Common/                Testcontainers Postgres, API factory, test JWTs
│   └── Qpi.Architecture.Tests/          checks the dependency rules below
```

The `Qpi.` prefix is **Proposed**.

**Host wiring:** `Program.cs` bootstraps everything: the event plumbing, each module's `.DI`, and `Qpi.Facade.DI`.

```csharp
builder.Services
    .AddInMemoryEvents()                                   // Qpi.Events: publisher + dispatcher
    .AddIdentityModule(builder.Configuration)
    .AddTenantsModule(builder.Configuration)               // also registers its IDomainEventsHandler implementations
    .AddPermissionsModule(builder.Configuration)           // also registers its IDomainEventsHandler implementations
    .AddFacade();                                          // Qpi.Facade.DI: facade services + permission authorization

builder.Services.AddControllers()
    .AddApplicationPart(typeof(SignUpController).Assembly);  // controllers live in Qpi.Facade.Controllers
```

**Migrations and seeding** are a separate step, never part of app startup: `Qpi.MigrationsRunner` (a console app) applies each module's migrations to its own schema in `qpi`, then runs the seeding steps (today: the permission catalogue from `PermissionCodes`). Both are idempotent. Locally run it before the API; in a deployment it runs once as its own task before the new API version starts. Integration tests call the same `DatabaseSetup.RunAsync` for each test database.

**Dependency rules (Proposed):**

| Project | May reference |
|---|---|
| `Qpi.Api` | `Qpi.Facade.Controllers`, `Qpi.Facade.DI`, every module's `.DI`, `Qpi.Events` (wiring only) |
| `Qpi.MigrationsRunner` | every module's `.DI` (its `Migrate…DatabaseAsync`), `Qpi.Facade.DI` (`SeedPermissionCatalogueAsync`) |
| `Qpi.Facade.Controllers` | `Qpi.Facade.Contracts` only |
| `Qpi.Facade.DI` | `Qpi.Facade.Contracts`, `Qpi.Facade.Services`, `Qpi.Facade.Controllers` (to register the authorization handler) |
| `Qpi.Facade.Services` | `Qpi.Facade.Contracts`, every module's `.Contracts` |
| `Qpi.Facade.Contracts` | nothing |
| `<Module>.Contracts` | nothing |
| `<Module>.Events.Contracts` | `Qpi.Events.Contracts` |
| `<Module>.DataAccess` | nothing from other modules |
| `<Module>.Services` | own `.Contracts`, `.DataAccess`, `.Events.Contracts` (to publish). **Nothing from other modules.** |
| `<Module>.Events` | own `.DataAccess`, `.Contracts` and `.Events.Contracts` (to publish after commit); other modules' `.Events.Contracts` (the events it handles), `Qpi.Events.Contracts` |
| `<Module>.DI` | all of its own module's projects, `Qpi.Events.Contracts`, `Qpi.Events` (to register its event handlers) |

- Controllers know only facade interfaces and API models. They never see a module's DTOs, services or DbContext.
- **Domain modules are isolated:** no module references the Facade, or any project of another module. The only exception is events: a module's `.Events` references the `.Events.Contracts` of the modules whose events it handles (Q19).
- `.Services` and `.Events` don't reference each other. When the same business logic is needed both from an API call and from an event, it lives in a service, and the handler calls that service through its module's `.Contracts`.
- Implementations stay `internal`; each `.DI` project can see its module's internals to register them.
- An architecture test (`src/Qpi.Architecture.Tests`) checks every project's assembly references against this table and fails CI if a rule is broken.

## Communication between modules

| Need | How |
|---|---|
| API use case | Controller → facade interface → facade service → module services |
| A use case needs data or actions from several modules | **The facade composes them**: `Facade.Services` calls each module's `.Contracts`. Modules never call each other. |
| React to something that happened in another module | **In-memory events** (decided in F-001) |

Each module commits **only its own schema** in its own transaction. No transaction spans modules, and that includes facades: a facade that calls two modules one after the other gets two separate commits. When a second step must follow a first one reliably, use an event instead.

**In-memory events:**
- **Event types** live in the publishing module's `.Events.Contracts`. **Handlers** live in the consuming module's `.Events`.
- **Handlers** implement `IEventHandler<TEvent>` (what they handle) and `IDomainEventsHandler` (a marker, so the module's `.DI` can register them all by scanning the assembly). They contain business logic and may use their own module's DbContext.
- The dispatcher resolves every `IEventHandler<UserRegistered>` from DI, so several modules can react to the same event without the publisher knowing about them.
- **Publish after commit, never before.** Otherwise a handler could act on a change that's later rolled back.
- **Dispatch (Proposed):** `IEventPublisher` writes events to an in-process `Channel<T>`. A `BackgroundService` reads them and runs each handler in its own DI scope, so with its own DbContext, connection and transaction. The HTTP request doesn't wait for handlers.
- **Handlers must cope with the same event twice.** For example, "create the tenant for this user" first checks whether it already exists. That's cheap now, and required if events later move to an outbox or RabbitMQ.
- **Retries:** a few in-memory retries with a short backoff; then the failure is logged with the event payload.
- **Library (Proposed):** a small hand-written dispatcher (about 50 lines). MediatR now needs a commercial licence for many uses; source-generated `Mediator` or Wolverine are alternatives if a library is wanted.

**Example:**

```csharp
// Qpi.Events.Contracts
public interface IEvent;
public interface IDomainEventsHandler;                    // marker for registration
public interface IEventHandler<in TEvent> where TEvent : IEvent
{
    Task HandleAsync(TEvent @event, CancellationToken ct);
}

// Qpi.Identity.Events.Contracts
public sealed record UserRegistered(Guid UserId, string Email, string TenantName, DateTimeOffset RegisteredAt) : IEvent;

// Qpi.Tenants.Events.Contracts
public sealed record TenantCreated(Guid TenantId, Guid AdminUserId, DateTimeOffset CreatedAt) : IEvent;

// Qpi.Tenants.Events
internal sealed class UserRegisteredHandler(TenantsDbContext db, IEventPublisher events, TimeProvider clock)
    : IEventHandler<UserRegistered>, IDomainEventsHandler
{
    public async Task HandleAsync(UserRegistered e, CancellationToken ct)
    {
        if (await db.Tenants.AnyAsync(t => t.CreatedBy == e.UserId, ct)) return;   // repeated event
        var tenant = Tenant.Create(e.TenantName, createdBy: e.UserId);              // slug generated from the name
        db.Tenants.Add(tenant);
        db.Memberships.Add(Membership.Create(tenant.Id, e.UserId));                 // no role: Permissions assigns quorum:admin
        await db.SaveChangesAsync(ct);

        await events.PublishAsync(new TenantCreated(tenant.Id, e.UserId, clock.GetUtcNow()), ct);  // after commit
    }
}
```

**Delivery guarantee: at most once.** An event is lost if the process stops between the commit and the handler finishing (a deploy, a crash, an exhausted retry). That's accepted, because:
- **Losses are accepted** at pet-project scale. What each lost event leaves behind, and why that's acceptable, is recorded in the feature that publishes it:
  - `UserRegistered` lost → a user with no tenant. An admin of another tenant can invite them (F-006), or a platform admin can create a tenant for them ([F-004](features/F-004-tenant-management.md)).
  - `TenantCreated` lost → a tenant with no roles, so its creator gets `403` everywhere. No automatic repair ([F-005](features/F-005-permission-matrix.md)).
  - `TenantDeleted` / `MemberRemoved` lost → leftover rows in Permissions, harmless ([F-004](features/F-004-tenant-management.md)).
- The `IEventPublisher` interface stays the same if delivery is later upgraded to an outbox (at-least-once) or to RabbitMQ for a module extracted as its own service.

## Facade

```csharp
// Qpi.Facade.Contracts
public sealed record SignUpRequest(string Email, string Password, string TenantName);
public sealed record SignUpResponse(Guid UserId);

public sealed class TenantNameTakenException(string tenantName)
    : Exception($"Tenant name '{tenantName}' is already taken.");

public interface IAccountFacade
{
    Task<SignUpResponse> SignUpAsync(SignUpRequest request, CancellationToken ct);
}

// Qpi.Facade.Services
internal sealed class AccountFacade(ITenantNameService tenantNames, ISignUpService signUp) : IAccountFacade
{
    public async Task<SignUpResponse> SignUpAsync(SignUpRequest request, CancellationToken ct)
    {
        if (!await tenantNames.IsNameAvailableAsync(request.TenantName, ct))      // Tenants checks the name's slug
            throw new TenantNameTakenException(request.TenantName);

        var result = await signUp.SignUpAsync(
            new SignUpParameters(request.Email, request.Password, request.TenantName), ct);
        return new SignUpResponse(result.UserId);
    }
}

// Qpi.Facade.Controllers
[ApiController, Route("api/v1/auth")]
public sealed class SignUpController(IAccountFacade accounts) : ControllerBase
{
    [HttpPost("sign-up"), AllowAnonymous]
    public async Task<IActionResult> SignUp(SignUpRequest request, CancellationToken ct)
    {
        try
        {
            var response = await accounts.SignUpAsync(request, ct);
            return StatusCode(StatusCodes.Status201Created, response);
        }
        catch (TenantNameTakenException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }
}
```

**What the facade does:**
- `Facade.Contracts` defines the **public API shape**: one facade method per use case, with its own request and response models. Module DTOs can change without changing the API.
- `Facade.Services` maps between API models and module parameters and results (hand-written mapping), and composes several modules when one API call needs more than one (for example "my tenants with my roles in each" = Tenants + Permissions).
- `Facade.Controllers` handles HTTP only: routing, status codes, `problem+json`, and permission attributes.
- **Errors:** facade services throw exceptions declared in `Facade.Contracts`. The controller catches them (`try`/`catch`) and decides the response (`400`, `404`, `409`, …) as `problem+json`.

**What the facade doesn't do:**
- Business logic: that stays in module services.
- Transactions across modules (see above).

## Authorization

Permissions are checked on **controllers and actions with attributes**, on every request, against current data (permissions are not in the token; see [F-005](features/F-005-permission-matrix.md)).

```csharp
[HttpDelete("tenants/{tenantId:guid}/members/{userId:guid}")]
[HasPermission(PermissionCodes.TenantMembersManage)]
public Task<IActionResult> RemoveMember(Guid tenantId, Guid userId, CancellationToken ct) => ...;
```

**How it works (Proposed):**

| Piece | Project | Role |
|---|---|---|
| `HasPermissionAttribute(string code)` | `Qpi.Facade.Controllers` | Derives from `AuthorizeAttribute` and sets `Policy = "permission:<code>"` |
| `PermissionPolicyProvider` (`IAuthorizationPolicyProvider`) | `Qpi.Facade.Controllers` | Builds a policy on the fly for any `permission:*` name, so there's no need to register one policy per permission |
| `PermissionAuthorizationHandler` | `Qpi.Facade.Controllers` | Reads `sub` from the token and `{tenantId}` from the route, and asks `IPermissionFacade.HasPermissionAsync(userId, tenantId, code)` |
| `IPermissionFacade` → `IPermissionService` | Facade → Permissions module | Resolves the member's role and its permissions. **No caching for now** (F-005): one query per check. |

- The handler goes through `IPermissionFacade`, so controllers still depend only on `Facade.Contracts`.
- **No valid token → `401`. Valid token without the permission → `403`.** A user who isn't a member of the route's `{tenantId}` gets `404` from the membership middleware before `HasPermission` runs (F-002).
- **Platform endpoints** (`/api/v1/platform/...`) use `[HasPlatformPermission(code)]` instead. It checks only the user, not a tenant, and is granted to `platform:admin` (see [F-005](features/F-005-permission-matrix.md#platform-admin)).
- `[AllowAnonymous]` marks the few public endpoints (sign-up, login, refresh). Every other endpoint requires authentication by default (a fallback policy in `Qpi.Api`).

## Conventions taken from the README

- Entity IDs are UUIDv7, created by the service.
- REST + JSON under `/api/v1/...`, with errors as RFC 9457 `problem+json`.
- ~~`tenant_id` comes from the access token, never from the request.~~ **Changed in F-002:** the tenant comes from the `{tenantId}` route parameter and is checked against the user's membership on every request. The token carries only the user.
- Configuration comes from environment variables and `appsettings`. **Secrets** come from **AWS Systems Manager Parameter Store (`SecureString`)** in the cloud (chosen over Secrets Manager because it's free; F-002), and from a git-ignored **`appsettings.Local.json`** locally.

## Conflicts with existing docs

These docs still describe the old approach, and should be updated once the decisions above are final:

- The root `README.md` describes the Authorization Code + PKCE flow and single sign-on through the Identity session cookie.
- The root `README.md` puts `roles` in the token, and Quorum APIs check them locally. With permissions checked on every request, Quorum services need a way to ask about permissions (Q6).

## Open questions

1. ~~Where do DbContexts, entities and migrations live?~~ **Answered:** in `<Module>.DataAccess`, with the same connection string for every module. Entities stay out of `.Contracts`: the facade and other modules only ever see DTOs.
2. ~~Where do HTTP endpoints live?~~ **Answered:** in `Qpi.Facade.Controllers` (ASP.NET Core controllers). `Qpi.Api` is only the host.
3. ~~What happened to `.Client`?~~ **Answered:** dropped. Other services call the HTTP API directly.
4. ~~Shared kernel.~~ **Answered:** none for now. Errors are exceptions declared in `Facade.Contracts` ([Facade](#facade)), and UUIDv7 comes from `Guid.CreateVersion7()`. A shared project is added only when real duplication shows up.
5. ~~ASP.NET Core Identity.~~ **Answered:** used in API-only mode (`AddIdentityCore`: `UserManager`, password hasher, lockout; no cookies or UI). **Proposed:** the Identity DbContext derives from `IdentityUserContext<User, Guid>`, which has no Identity role tables, because roles live in the Permissions module.
6. ~~How do other services check permissions?~~ **Answered in F-005:** on every request, each Quorum service calls Identity (`GET /api/v1/tenants/{tenantId}/me/permissions` with the user's token). No caching for now; Redis caching later.
7. ~~Single sign-on.~~ **Answered:** out of scope for now. Users log in to the Portal and to quorum-app separately.
8. ~~Events and Redis now or later?~~ **Answered:** later. The first version uses in-memory events between modules, keeps lockout in Postgres and caches nothing. RabbitMQ and Redis come with their own features.
9. ~~Subscriptions.~~ **Answered:** out of scope. Removed from this repo's README.
10. ~~Shared event plumbing.~~ **Answered:** `Qpi.Events.Contracts` and `Qpi.Events` are shared; each module's `.Events.Contracts` holds only its own events.
11. ~~Handler interfaces.~~ **Answered:** handlers are services in `.Events` implementing `IEventHandler<TEvent>` and `IDomainEventsHandler`, and they contain business logic.
12. ~~Empty projects.~~ **Answered:** a module without events skips its `.Events*` projects.
13. ~~How is the facade organised?~~ **Answered:** `Qpi.Facade.Contracts` (interfaces, request/response models), `Qpi.Facade.Services` (implementations), `Qpi.Facade.Controllers` (controllers using the contracts).
14. ~~Can modules call each other synchronously?~~ **Answered:** no. Only the Facade sees domain module contracts; domain modules stay isolated.
15. ~~Where are permissions checked?~~ **Answered:** on controllers, with attributes such as `[HasPermission(...)]`. See [Authorization](#authorization).
16. ~~Mapping.~~ **Answered:** hand-written.
17. ~~Where do permission codes live?~~ **Answered:** `PermissionCodes` in `Qpi.Facade.Contracts`. The Permissions module can't reference it (it's isolated), so see Q20.
18. ~~How is the facade registered?~~ **Answered:** `AddFacade()` in `Qpi.Facade.DI`. `Program.cs` bootstraps everything.
19. ~~Events as the one exception to isolation.~~ **Answered:** allowed. A module's `.Events` may reference the `.Events.Contracts` of the modules whose events it handles; that's the only cross-module reference. Original question: In-memory events (decided in F-001) need `Qpi.Tenants.Events` to reference `Qpi.Identity.Events.Contracts` to know what `UserRegistered` looks like. Is that reference allowed as the single exception? The alternative is for `Qpi.Facade.Services` to handle events and call the target module, but then the facade gains business logic and becomes a mediator.
20. ~~Permission codes in two places.~~ **Answered: (b)**, the facade passes the catalogue to the Permissions module, as a seeding step of `Qpi.MigrationsRunner`. Original question: The Permissions module needs the codes too (default roles grant them, and it stores them). Since it can't see `Qpi.Facade.Contracts`, either (a) it keeps its own list and a unit test checks that both lists match, or (b) the facade passes the catalogue to the Permissions module at startup (for example `IPermissionService.SyncCatalogue(PermissionCodes.All)`), so the Permissions module never hard-codes codes. (b) keeps one source of truth.
