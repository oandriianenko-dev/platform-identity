# platform-identity: architecture

The decisions that apply to every feature in this repo. Feature specs in [features/](features/) assume these and only describe their own part.

Sources: `instructions.md` and the developer's answers to the first round of questions. F-001 to F-005 are implemented as described here; if code and this document disagree, that's a bug in one of them. Anything marked **Proposed** is a suggestion still waiting for confirmation. Anything marked **Open** is listed under [Open questions](#open-questions).

## Decisions

| Concern | Decision |
|---|---|
| Runtime | .NET 10, ASP.NET Core |
| Shape | **Pure REST API.** No Razor pages and no server-rendered UI. A separate SPA renders sign-up, sign-in and everything else. |
| Sign-in | `POST /api/v1/auth/login` with email and password returns an access token (RS256 JWT, 10 minutes) and a refresh token (7 days, rotated by `POST /api/v1/auth/refresh`). There is no OIDC redirect flow. |
| Data access | Entity Framework Core |
| Users and passwords | ASP.NET Core Identity in API-only mode (Q5) |
| Database | PostgreSQL, database **`qpi`** (Quorum Platform Identity), always lower case |
| Local database | Local Postgres, user `postgres`; the connection string is in `src/Qpi.Api/appsettings.Development.json` |
| Migrations and seeding | **A separate step, never at app startup:** the `Qpi.MigrationsRunner` console app applies every module's migrations, then seeds (see [Migrations and seeding](#migrations-and-seeding)) |
| API documentation | OpenAPI generated from XML doc comments, shown with Scalar at `/docs` outside Production; must be kept complete (see [API documentation](#api-documentation)) |
| Tests | xUnit v3. Unit tests for pure logic; integration tests through the real API on a Testcontainers PostgreSQL, one database per test (see [Testing](#testing)) |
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
| **Identity** | `identity` | Users, credentials, sign-up, login, access and refresh tokens | [F-001](features/completed/F-001-user-registration.md), [F-002](features/completed/F-002-authentication.md), [F-003](features/completed/F-003-refresh-tokens.md) |
| **Tenants** | `tenants` | Tenants, memberships (user ↔ tenant) | [F-004](features/completed/F-004-tenant-management.md) |
| **Permissions** | `permissions` | Permissions, roles, the permission matrix, permission checks | [F-005](features/completed/F-005-permission-matrix.md) |

## Layers

```
HTTP ─► Qpi.Api (host) ─► Facade.Controllers ─► Facade.Services ─► Domain modules (Identity, Tenants, Permissions)
                          [HasPermission]       (via Facade.Contracts)      │  ▲
                                                                            └──┘ in-memory events between modules
```

- **Domain modules are inner modules and stay isolated from each other.** Controllers never call them directly, and no domain module references another module's `.Contracts`. Only `Qpi.Facade.Services` sees module contracts, and it does all composition across modules.
- **The Facade** (Facade pattern) is the only way HTTP reaches the modules. It has four projects:
  - `Qpi.Facade.Contracts` holds facade interfaces and API request/response models;
  - `Qpi.Facade.Services` implements them on top of the modules;
  - `Qpi.Facade.Controllers` holds the ASP.NET Core controllers, which use only `Facade.Contracts`;
  - `Qpi.Facade.DI` holds `AddFacade()`.
- **Permissions are checked on controllers** with attributes (`[HasPermission(...)]`), before any facade code runs. See [Authorization](#authorization).
- **`Qpi.Api` is only the host:** `Program.cs`, middleware, authentication and OpenAPI setup, and registering the modules and the facade. It never changes the database schema.

## Project structure

Each domain module has up to seven projects:

| Project | Contains |
|---|---|
| **`<Module>.Contracts`** | Service interfaces, DTOs, result DTOs, and the parameter objects the services take. The Facade and other modules may reference it. |
| **`<Module>.Services`** | Service implementations: business logic. Services inject the DbContext and make the database changes. |
| **`<Module>.DataAccess`** | The module's DbContext, entities, EF configurations and migrations, for its own schema. All modules use the same connection string (one `qpi` database); the project exists to separate concerns. |
| **`<Module>.Events.Contracts`** | The events this module **publishes** (for example `UserRegistered` in `Qpi.Identity.Events.Contracts`). Other modules may reference it. |
| **`<Module>.Events`** | **Event handlers:** services that react to events (this module's own or other modules') and perform business logic. Each one implements `IEventHandler<TEvent>` and `IDomainEventsHandler`, for example `UserRegisteredHandler` in `Qpi.Tenants.Events`. |
| **`<Module>.DI`** | One extension method that registers the whole module in DI, including its event handlers, for example `services.AddIdentityModule(configuration)`, and `Migrate<Module>DatabaseAsync()`, which `Qpi.MigrationsRunner` calls. |
| **`<Module>.Tests`** | The module's unit and integration tests (see [Testing](#testing)). |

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
| **`Qpi.Facade.Contracts`** | Facade interfaces (`IAccountFacade`, `IAuthFacade`, `ITenantFacade`, `IPermissionFacade`), API request and response models, facade exceptions, `PermissionCodes` (the permission code constants used by `[HasPermission]`). Fully XML-documented: it's the API docs. |
| **`Qpi.Facade.Services`** | Facade implementations: map requests to module parameters, call module services, map results to responses. Mapping is **hand-written**. |
| **`Qpi.Facade.Controllers`** | ASP.NET Core controllers, `[HasPermission]` / `[HasPlatformPermission]` with their policy provider and handlers, the tenant membership middleware. Fully XML-documented. |
| **`Qpi.Facade.DI`** | `AddFacade()`: registers the facade services and the permission authorization (policy provider, handlers); `SeedPermissionCatalogueAsync()`, which `Qpi.MigrationsRunner` calls |
| **`Qpi.Facade.Tests`** | Pipeline tests through the whole API (membership middleware, permissions, the sign-up → login → `quorum:admin` chain) and the API docs tests |

**Shared and tooling projects:**

| Project | Contains |
|---|---|
| **`Qpi.Events.Contracts`** | `IEvent`, `IEventHandler<TEvent>`, the `IDomainEventsHandler` marker, `IEventPublisher` |
| **`Qpi.Events`** | The in-memory dispatcher (`Channel<T>` + `BackgroundService`), and registering every `IDomainEventsHandler` found in a module's assembly |
| **`Qpi.MigrationsRunner`** | Console app: `DatabaseSetup.RunAsync` applies every module's migrations, then seeds. See [Migrations and seeding](#migrations-and-seeding). |
| **`Qpi.Tests.Common`** | Shared test infrastructure: `PostgresFixture` (Testcontainers), `QpiApiFactory`, `TestJwt` |
| **`Qpi.Architecture.Tests`** | Checks every project's references against the [dependency rules](#dependency-rules) |

```
platform-identity/
├── src/
│   ├── Qpi.Api/                         host only: Program.cs, middleware, JWT setup, registrations
│   ├── Qpi.MigrationsRunner/            console app: applies every module's migrations, then seeds (the API never migrates)
│   ├── Qpi.Facade/
│   │   ├── Qpi.Facade.Contracts/        IAccountFacade, IAuthFacade, ITenantFacade, IPermissionFacade; models; exceptions; PermissionCodes
│   │   ├── Qpi.Facade.Services/         facade implementations
│   │   ├── Qpi.Facade.Controllers/      controllers, [HasPermission], authorization handlers, membership middleware
│   │   ├── Qpi.Facade.DI/               AddFacade(), SeedPermissionCatalogueAsync()
│   │   └── Qpi.Facade.Tests/            pipeline tests, API docs tests
│   ├── Qpi.Identity/
│   │   ├── Qpi.Identity.Contracts/
│   │   ├── Qpi.Identity.Services/
│   │   ├── Qpi.Identity.DataAccess/
│   │   ├── Qpi.Identity.Events.Contracts/   UserRegistered
│   │   ├── Qpi.Identity.DI/                 (no .Events: Identity handles no events)
│   │   └── Qpi.Identity.Tests/
│   ├── Qpi.Tenants/
│   │   ├── Qpi.Tenants.Contracts/
│   │   ├── Qpi.Tenants.Services/
│   │   ├── Qpi.Tenants.DataAccess/
│   │   ├── Qpi.Tenants.Events.Contracts/    TenantCreated, TenantDeleted, MemberRemoved
│   │   ├── Qpi.Tenants.Events/              handles UserRegistered
│   │   ├── Qpi.Tenants.DI/
│   │   └── Qpi.Tenants.Tests/
│   ├── Qpi.Permissions/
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

**Host wiring:** `Program.cs` bootstraps everything: the event plumbing, each module's `.DI`, and `Qpi.Facade.DI`.

```csharp
builder.Services
    .AddInMemoryEvents()                                   // Qpi.Events: publisher + dispatcher
    .AddIdentityModule(builder.Configuration)
    .AddTenantsModule(builder.Configuration)               // also registers its IDomainEventsHandler implementations
    .AddPermissionsModule(builder.Configuration)           // also registers its IDomainEventsHandler implementations
    .AddFacade();                                          // Qpi.Facade.DI: facade services + permission authorization

builder.Services.AddControllers()
    .AddApplicationPart(typeof(HasPermissionAttribute).Assembly);  // controllers live in Qpi.Facade.Controllers
builder.Services.AddQpiOpenApi();                              // API docs, see Setup/OpenApiSetup.cs
// + JWT bearer validation (Setup/JwtBearerSetup.cs), a fallback policy requiring authentication, the sign-up rate limiter

app.UseRouting();              // route values ({tenantId}) are known from here on
app.UseRateLimiter();          // [EnableRateLimiting] → 429
app.UseAuthentication();       // the user (sub) is known from here on
app.UseTenantMembership();     // not a member of {tenantId} → 404
app.UseAuthorization();        // [HasPermission] → 403
app.MapControllers();
// outside Production: /openapi/v1.json and the Scalar UI at /docs
```

Nothing in `Program.cs` touches the database schema: that's [`Qpi.MigrationsRunner`](#migrations-and-seeding).

### Dependency rules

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
| `<Module>.Tests`, `Qpi.Facade.Tests` | the projects they test, other modules' `.Contracts` / `.Events.Contracts` (for fakes and events), `Qpi.Tests.Common` (not checked by the architecture test) |
| `Qpi.Tests.Common` | `Qpi.Api` (to host it), `Qpi.MigrationsRunner` (to set up each test database) |

- Controllers know only facade interfaces and API models. They never see a module's DTOs, services or DbContext.
- **Domain modules are isolated:** no module references the Facade, or any project of another module. The only exception is events: a module's `.Events` references the `.Events.Contracts` of the modules whose events it handles (Q19).
- `.Services` and `.Events` don't reference each other. When the same business logic is needed both from an API call and from an event, it lives in a service, and the handler calls that service through its module's `.Contracts`.
- Implementations stay `internal`; each `.DI` project can see its module's internals to register them, and test projects can see every project's internals (`InternalsVisibleTo` in `Directory.Build.props`).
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
- **Dispatch:** `IEventPublisher` writes events to an in-process `Channel<T>`. A `BackgroundService` reads them and runs each handler in its own DI scope, so with its own DbContext, connection and transaction. The HTTP request doesn't wait for handlers.
- **Handlers must cope with the same event twice.** For example, "create the tenant for this user" first checks whether it already exists. That's cheap now, and required if events later move to an outbox or RabbitMQ.
- **Retries:** a few in-memory retries with a short backoff; then the failure is logged with the event payload.
- **Library:** none; a small hand-written dispatcher in `Qpi.Events`. MediatR now needs a commercial licence for many uses; source-generated `Mediator` or Wolverine are alternatives if a library is wanted later.
- **Tests** wait for handlers with `QpiApiFactory.WhenEventsHandledAsync()`, which completes when no event is queued or running, including events that handlers publish.

**Example** (simplified; the real handler calls `ITenantService.CreateAsync` from its module's `.Contracts`):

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
  - `UserRegistered` lost → a user with no tenant. An admin of another tenant can invite them (F-006), or a platform admin can create a tenant for them ([F-004](features/completed/F-004-tenant-management.md)).
  - `TenantCreated` lost → a tenant with no roles, so its creator gets `403` everywhere. No automatic repair ([F-005](features/completed/F-005-permission-matrix.md)).
  - `TenantDeleted` / `MemberRemoved` lost → leftover rows in Permissions, harmless ([F-004](features/completed/F-004-tenant-management.md)).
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

Permissions are checked on **controllers and actions with attributes**, on every request, against current data (permissions are not in the token; see [F-005](features/completed/F-005-permission-matrix.md)).

```csharp
[HttpDelete("tenants/{tenantId:guid}/members/{userId:guid}")]
[HasPermission(PermissionCodes.TenantMembersManage)]
public Task<IActionResult> RemoveMember(Guid tenantId, Guid userId, CancellationToken ct) => ...;
```

**How it works:**

| Piece | Project | Role |
|---|---|---|
| `HasPermissionAttribute(string code)` | `Qpi.Facade.Controllers` | Derives from `AuthorizeAttribute` and sets `Policy = "permission:<code>"` |
| `PermissionPolicyProvider` (`IAuthorizationPolicyProvider`) | `Qpi.Facade.Controllers` | Builds a policy on the fly for any `permission:*` name, so there's no need to register one policy per permission |
| `PermissionAuthorizationHandler` | `Qpi.Facade.Controllers` | Reads `sub` from the token and `{tenantId}` from the route, and asks `IPermissionFacade.HasPermissionAsync(userId, tenantId, code)` |
| `IPermissionFacade` → `IPermissionService` | Facade → Permissions module | Resolves the member's role and its permissions. **No caching for now** (F-005): one query per check. |
| `HasPlatformPermissionAttribute(string code)` + its handler | `Qpi.Facade.Controllers` | The same for platform-wide codes (`platform-permission:<code>`); granted to user IDs in `PlatformAdmins:UserIds` |
| `TenantMembershipMiddleware` (`UseTenantMembership()`) | `Qpi.Facade.Controllers` | Runs between authentication and authorization on endpoints with a `{tenantId}` route parameter: not a member → `404` (F-002) |

- The handler goes through `IPermissionFacade`, so controllers still depend only on `Facade.Contracts`.
- **No valid token → `401`. Valid token without the permission → `403`.** A user who isn't a member of the route's `{tenantId}` gets `404` from the membership middleware before `HasPermission` runs (F-002).
- **Platform endpoints** (`/api/v1/platform/...`) use `[HasPlatformPermission(code)]` instead. It checks only the user, not a tenant, and is granted to `platform:admin` (see [F-005](features/completed/F-005-permission-matrix.md#platform-admin)).
- `[AllowAnonymous]` marks the few public endpoints (sign-up, login, refresh). Every other endpoint requires authentication by default (a fallback policy in `Qpi.Api`).

## Migrations and seeding

The database schema is changed by one thing only: **`Qpi.MigrationsRunner`**, a console app. The API never migrates or seeds at startup, so several API instances can start at once without racing each other, and a deployment applies schema changes once, as its own step.

- **What it does:** `DatabaseSetup.RunAsync(connectionString)` registers the modules as the API does, calls each module's `Migrate<Module>DatabaseAsync()` (Identity, Tenants, Permissions; each migrates only its own schema, with its own `__ef_migrations_history` table), then runs the seeding steps. Today there is one: `SeedPermissionCatalogueAsync()` passes `PermissionCodes.All` to the Permissions module (Q20). Both steps are idempotent, so running it again is safe.
- **Configuration:** `ConnectionStrings:Qpi`, read from the API's own `appsettings*.json` (copied next to the runner at build time), the environment (`ConnectionStrings__Qpi`) or the command line. Exit code `0` on success, `1` on failure, so a pipeline can stop on it.
- **Locally:** `dotnet run --project src/Qpi.MigrationsRunner`, then start the API. Run it again after pulling new migrations.
- **In a deployment:** a one-off task (ECS task, Kubernetes Job) that runs before the new API version starts.
- **In tests:** `QpiApiFactory` calls the same `DatabaseSetup.RunAsync` for each test database before the API starts, so tests use exactly what deployments use.
- **Adding a migration** (one DbContext per module; `dotnet ef` is a local tool, so run `dotnet tool restore` once after cloning): `dotnet ef migrations add <Name> -p src/Qpi.<Module>/Qpi.<Module>.DataAccess -s src/Qpi.Api -c <Context> -o Migrations`, where `<Context>` is `IdentityModuleDbContext`, `TenantsDbContext` or `PermissionsDbContext`. `dotnet ef` uses the design-time factory in the module's `Design/` folder.
- **Adding seed data:** a seeding step lives with the code that owns the data (as the catalogue sync lives in the facade), is exposed from that project's `.DI`, is idempotent, and is called from `DatabaseSetup` after the migrations.

## Testing

| Kind | Where | What it uses |
|---|---|---|
| **Unit** | `<Module>.Tests/Unit/` | Pure logic (rules, policies, facades with fakes). No host, no database. |
| **Integration** | `<Module>.Tests/Integration/`, `Qpi.Facade.Tests/Integration/` | The real API in memory (`WebApplicationFactory<Program>`) on a real PostgreSQL |
| **Architecture** | `Qpi.Architecture.Tests` | Project references against the [dependency rules](#dependency-rules) |

**Integration test database:**
- **Testcontainers** (`Testcontainers.PostgreSql`) starts one `postgres:17-alpine` container per test project (`PostgresFixture`, an xUnit assembly fixture). Docker must be running.
- **One database per test:** each test creates its own `QpiApiFactory`, which gets a new `qpi_test_<guid>` database in that container, migrated and seeded by `DatabaseSetup.RunAsync` before the API starts. Tests never share data, so they run in parallel in any order, and **nothing needs clearing**: the databases disappear with the container at the end of the run.
- **The factory** also sets a fake clock (`FakeTimeProvider`, moved with `api.Clock.Advance(...)`; token validation reads it too), the test signing key, and helpers: `CreateClientFor(userId)` (a client with a `TestJwt` token), `PublishAndWaitAsync(event)`, `WhenEventsHandledAsync()`, `WithScopeAsync(...)`.

**Test data**, in order of preference:
1. Through the real API: sign up, log in, call endpoints with the real token.
2. By publishing an event as another module would (`UserRegistered`, `TenantCreated`), which runs the real handlers.
3. Directly through a DbContext or SQL, only where no API exists yet (for example adding a second member before invitations, F-006).
4. A test double in `Fakes/` for another module's contract, when a module is tested on its own.

## API documentation

**The API documentation must be created and kept up to date with every change to the API.** It's generated from the code, so documenting the code is documenting the API. It's served at `/openapi/v1.json`, with the Scalar UI at `/docs`, in every environment except Production.

- **Every endpoint** (controllers in `Qpi.Facade.Controllers`) has XML doc comments: `<summary>`, `<remarks>` where useful, `<param>` for each parameter, and one `<response code="...">` for each status code it can return, with a matching `[ProducesResponseType<T>]` (or `[ProducesResponseType<ProblemDetails>(code, "application/problem+json")]` for errors). Actions with a body declare `[Consumes("application/json")]`; controllers don't declare `[Produces]`.
- **Every DTO and property** (`Qpi.Facade.Contracts`) has a `<summary>` and a `<param>` per property, including its rules (lengths, allowed values) and when it can be `null`.
- **Every error** an endpoint returns is listed with its status code and what causes it. Responses that come from the pipeline (`401` no token, `404` not a member of `{tenantId}`, `403` missing permission, `429` rate limit) and the Bearer scheme are added automatically by `src/Qpi.Api/Setup/OpenApiSetup.cs`, so actions don't repeat them.
- **It's enforced:** `Qpi.Facade.Contracts` and `Qpi.Facade.Controllers` build with `GenerateDocumentationFile`, so an undocumented public type or member fails the build, and `ApiDocsTests` (`Qpi.Facade.Tests`) fail if any operation, response, parameter or DTO property in the generated document has no description.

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
5. ~~ASP.NET Core Identity.~~ **Answered:** used in API-only mode (`AddIdentityCore`: `UserManager`, password hasher, lockout; no cookies or UI). The Identity DbContext derives from `IdentityUserContext<User, Guid>`, which has no Identity role tables, because roles live in the Permissions module.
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
