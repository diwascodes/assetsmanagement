# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

IATS (Infrastructure Asset Tracking System): an ASP.NET Core (.NET 10, C# 14) modular monolith with MVC views and a versioned REST API, backed by PostgreSQL. All projects, namespaces and new code use the `Iats.*` prefix (no company prefix). The solution file is `Iats.slnx`.

## Commands

```bash
dotnet build Iats.slnx
dotnet run --project src/Host/Iats.Host                 # needs Postgres on localhost:5432 (see appsettings.json)

dotnet test Iats.slnx                                    # all tests; integration tests need Docker
dotnet test Iats.slnx --filter "FullyQualifiedName~UnitTests"   # unit tests only, no Docker
dotnet test tests/UnitTests/Iats.Modules.Assets.UnitTests --filter "FullyQualifiedName~AssetServiceTests.CreateAsync_WithValidRequest_AddsAssetAndReturnsSuccess"

# EF Core migrations (per module; each Infrastructure project has an IDesignTimeDbContextFactory, so it is its own startup project)
dotnet ef migrations add <Name> --project src/Modules/Assets/Iats.Modules.Assets.Infrastructure --startup-project src/Modules/Assets/Iats.Modules.Assets.Infrastructure
dotnet ef database update      --project src/Modules/Assets/Iats.Modules.Assets.Infrastructure --startup-project src/Modules/Assets/Iats.Modules.Assets.Infrastructure
dotnet ef migrations has-pending-model-changes --project <module Infrastructure> --startup-project <same>
```

Package versions are centrally managed in `Directory.Packages.props` (add `<PackageReference Include="X" />` without a version in csproj files). Common build settings (net10.0, nullable, LangVersion 14, InvariantGlobalization) come from `Directory.Build.props`. SDK pinned in `global.json`.

Tests: xUnit + FluentAssertions + Moq. Integration tests use `WebApplicationFactory<Program>` with a Testcontainers `postgres:17-alpine` instance (`CustomWebApplicationFactory`) and need antiforgery handling for MVC form posts (`AntiforgeryHttpClientExtensions`).

## Architecture

### Modules
`src/Modules/<Module>/` each split into Clean Architecture layers:
- `Iats.Modules.<M>.Domain`: entities/aggregates (built on `Iats.SharedKernel`: `Entity`, `AggregateRoot`, `AuditableEntity`, `ValueObject`, `Result`/`Error`, `IRepository`, `IUnitOfWork`)
- `.Application`: service interfaces + implementations, DTOs, request records, and the module's permission constants (e.g. `AssetsPermissions`)
- `.Infrastructure`: EF Core `DbContext`, repositories, migrations, and an `Add<M>Module(IServiceCollection, IConfiguration)` extension that wires everything up
- `.Api`: a Razor Class Library holding both API controllers and MVC UI controllers + views for the module

Modules: **Assets** (the core domain, formerly "Items"), **Identity**, **Reporting**, **Notifications** (Reporting/Notifications are mostly stubs).

### Wiring a module into the Host
Adding a module requires touching `src/Host/Iats.Host` in three places:
1. A `ModuleRegistration/<M>ModuleRegistrar : IModuleRegistrar` that calls the module's `Add<M>Module` extension.
2. Add the registrar to the `modules` array in `Program.cs`.
3. `.AddApplicationPart(typeof(Iats.Modules.<M>.Api.AssemblyMarker).Assembly)` in `Program.cs` so MVC discovers the module's controllers/views. Also add project references in `Iats.Host.csproj` and the project to `Iats.slnx`.

### Data
- One Postgres database (`ConnectionStrings:Default`), **one schema per module**: each DbContext calls `HasDefaultSchema("<module>")` and keeps its own `__EFMigrationsHistory` in that schema (configured in both the module's `Add<M>Module` and its design-time factory; keep them in sync).
- Each module has its own migrations folder and its own `IUnitOfWork` implementation.
- Only the Identity DbContext is migrated at startup (`IdentitySeedData.SeedAsync` in `Program.cs`, which also seeds roles, role→permission rows and the admin user from `Identity:SeedAdmin`). The Assets schema is **not** migrated automatically; apply it with `dotnet ef database update`.

### Authorization (permission-based)
- Identity uses ASP.NET Identity with cookie auth (`/Account/Login`).
- Permissions are strings like `assets.read`, stored per role in the `RolePermission` table. `PermissionClaimsTransformation` adds them as claims on each request (cached 5 min via `ICacheService`).
- Each module registers its permission policies with `services.AddPermissionPolicy(<constant>)`; controllers use `[Authorize(Policy = AssetsPermissions.Read)]`. `PermissionAuthorizationHandler` checks the claim. There is also an `AdminRole` policy.
- New permissions must also be added to the role seed list in `IdentitySeedData` (it only seeds when the table is empty).
- Login goes through `AuthenticationProviderFactory`, which picks an `IAuthenticationProvider` from `Authentication:Provider` (`UsernamePassword`, `EntraId`, `Ldap`; the last two are placeholders).

### Web layer
- API routes are versioned: `api/v{version:apiVersion}/...` with `[ApiVersion(1.0)]` (Asp.Versioning). OpenAPI is exposed via `MapOpenApi()`.
- Services return `Result`/`Result<T>`; controllers map them to HTTP responses. Unhandled exceptions are converted to ProblemDetails by `GlobalExceptionHandler`, and responses carry a correlation id (`CorrelationIdMiddleware`). Logging is Serilog.
- Cross-cutting infrastructure (auth, caching, error handling, health checks, versioning, logging) lives in `src/BuildingBlocks/Iats.Infrastructure.Common` as `AddApp*`/`UseApp*` extensions.

### UI
- The shared layout `src/Host/Iats.Host/Views/Shared/_Layout.cshtml` uses **AdminLTE 4** (Bootstrap 5.3 + Bootstrap Icons), vendored as static files under `wwwroot/lib/` (no npm/LibMan). Material-style overrides for the top bar (`.md-appbar`) and sidebar (`.md-drawer`) are in `wwwroot/css/site.css`.
- Module views in the RCLs inherit the Host's `_ViewStart`/layout. The sidebar menu and the active-link highlighting are hard-coded in `_Layout.cshtml`; add new pages there.
- Pages can set `ViewData["Title"]`, plus `ViewData["Breadcrumb"]` / `ViewData["BreadcrumbController"]` for a parent breadcrumb.
- `/Assets/Create` currently renders the form only; it does not post anywhere.
