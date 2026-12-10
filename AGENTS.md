# AGENTS.md

Guidance for AI agents working in this repo. Keep changes verified against code and tests.

## Build & test

- .NET 10 pinned in `global.json`; solution is `SkillSync.slnx`.
- `dotnet build -c Release` is the lint step (analyzers + `.editorconfig` via `EnforceCodeStyleInBuild`); there is no separate lint/format command.
- `dotnet test` runs xUnit. Focused runs: `dotnet test tests/SkillSync.ArchitectureTests` and `dotnet test tests/SkillSync.Identity.UnitTests --filter FullyQualifiedName~RefreshTokenTests`.
- Warnings are errors only when `CI=true` (`Directory.Build.props`). Before finishing locally (PowerShell): `$env:CI = 'true'; dotnet build -c Release`. CI also fails on vulnerable NuGet packages.
- Treat architecture-test failures as design errors, not tests to loosen.

## Architecture (enforced by tests — do not weaken)

- Modules (`ModuleCatalog.Names`): Identity, Catalogue, Learning, Payments, Affiliates, Community, AiAssistant, Admin.
- Each module has `SkillSync.<Name>` and `SkillSync.<Name>.Contracts` under `src/Modules/<Name>/`.
- A module may reference only `SkillSync.SharedKernel` and its own `.Contracts`. `.Contracts` reference only `SkillSync.SharedKernel` and must have no `PackageReference`/`FrameworkReference`. `SkillSync.SharedKernel` references nothing.
- Layers are namespaces inside the module assembly: `SkillSync.<Name>.{Domain,Application,Infrastructure,Endpoints}`. Allowed dependency direction: `Domain` ← `Application`/`Infrastructure` ← `Endpoints`. Domain and Application must not touch EF Core/ASP.NET; Endpoints must not touch Infrastructure; Infrastructure must not touch Endpoints.
- Exactly one public type per module: `public static class <Name>Module`. Everything else (DbContexts, handlers, endpoints, etc.) is `internal`; `IdentityModule.cs` is the reference layout.
- `src/Modules/Directory.Build.props` adds `FrameworkReference Microsoft.AspNetCore.App` to every non-`.Contracts` module project. That is why modules can use ASP.NET types; Contracts cannot.
- Adding a module also requires updating: `ModuleCatalog.Names`, the `ProjectReference`s in `tests/SkillSync.ArchitectureTests`, `SkillSync.slnx`, and API wiring (`src/SkillSync.Api/Program.cs` + `SkillSync.Api.csproj`).

## Runtime config (API crashes without these)

- `Jwt:SecretKey` (base64, must decode to >= 32 bytes), `Jwt:Issuer`, `Jwt:Audience` — read in `Program.cs`/`IdentityModule`.
- `ConnectionStrings:DefaultConnection` (PostgreSQL via Npgsql) — required by `IdentityModule`.
- `Program.cs` calls `InitializeAsync()` to seed roles, so startup needs a reachable database.
- `appsettings*.json` must contain no secrets: `SecretsTests` rejects non-empty values whose key matches `password|secret|signingkey|apikey|token|privatekey`, and connection strings containing `Password=`. Use user-secrets/env (`Jwt__SecretKey`). gitleaks scans pushed history.

## Conventions & gotchas

- Return `SkillSync.SharedKernel.Results.Result` / `Result<T>` with `DomainError` (not exceptions). Commands/queries implement `ICommand`/`IQuery` from `SkillSync.SharedKernel.Messaging` (folder/namespace is `Messaging`, single s).
- Endpoints return `Result`; `ResultEndpointFilter` maps `ErrorType` to HTTP status via `ResultExtensions`.
- Integration events live in `<Module>.Contracts/Events`; consumers implement `IIntegrationEventConsumer<T>`. Each module's outbox processor is driven by the Worker's `OutboxBackgroundService` (10s interval).
- `src/SkillSync.Worker/Messaging/IntegrationEventRegistration.cs` declares `namespace SkillSync.Api.Messaging` even though it lives in Worker — don't rename casually.
- Identity EF migrations live in `.../Infrastructure/Persistence/Migrations`; the DbContext is internal and there is no design-time factory.
- `SkillSync.Identity` exposes internals to `SkillSync.Identity.UnitTests` via `Properties/AssemblyInfo.cs`; add `InternalsVisibleTo` if a new test project must reach internal types.
- Tracked junk at repo root (`IIdentityOutboxProcessor.cs`, `rcModules…User.cs`) belongs to no project; safe to delete/ignore.
- `.github/dependonabot.yml` is misspelled (should be `dependabot.yml`), so Dependabot is inactive; renaming it is a valid fix.

## Email (Identity module)
- Provider: Resend (HTTP API, https://api.resend.com/). Config section `Email`: `Email:Provider` (`Fake`/`Resend`), `Email:WebAppBaseUrl`, `Email:Resend:ApiKey`, `Email:Resend:From`. User-secrets keys: `Email__Provider`, `Email__WebAppBaseUrl`, `Email__Resend__ApiKey`, `Email__Resend__From`. Render env vars use the same double-underscore names.
- Fake sender is used only outside production; production requires ApiKey and From.

## Repo etiquette

- Branch off `main` as `feature/<name>`, `chore/<name>`, or `fix/<name>`.
- Conventional Commits (`feat:`, `fix:`, `ci:`, `chore:`), imperative mood.
