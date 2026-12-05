# Learning Log

## Current

- **Phase:** 1 — Solution skeleton
- **Step:** 1.4

## Concepts covered

- `global.json` pins the SDK; without it `dotnet` uses the newest installed SDK.
- `rollForward` values; `latestFeature` stays on major 10, `latestMajor` jumps to 11 (tried it, saw 11.0.100).
- SDK versus runtime; version anatomy (major.minor.feature-band+patch).
- Local tools: `dotnet-tools.json` manifest, `dotnet tool restore`.
- Why `dotnet-ef` must match EF Core: the tool drives `Microsoft.EntityFrameworkCore.Design` inside the project.
- `Program.cs`: top-level statements; services before `Build()`, middleware pipeline after.
- Client and Server are two hosts with two DI containers; the browser can't use server services.
- Solution (`.slnx`) = list of projects; `ProjectReference` = real dependency. Transitive references compile, but reference what you use directly.

## Weak spots to revisit

- Mixed up behaviour with and without `global.json` (Phase 0 check Q1). Revisit in 1.1: look at `<TargetFramework>` in the generated csproj.
- Thought `global.json` picks tools; it's `dotnet-tools.json` (Q2). Two files, two jobs.
- Tool versus design-time package split (Q3). Revisit in 2.3 when running the first migration.
- Step 1.1: still credited `dotnet-ef` with choosing `net10.0`; it was `global.json` choosing SDK 10. **Second miss on this; ask again at the end of Phase 1.**
- Step 1.1: services (`AddInteractiveWebAssemblyComponents`) versus endpoint setup (`AddInteractiveWebAssemblyRenderMode`, `AddAdditionalAssemblies`). Found the first, not the second.
- Step 1.3: what may live in `Shared` ("any data manipulation" — too broad). Rule: everything in Shared is downloaded to the browser; no secrets, no EF Core, no trusted checks. Revisit in 2.5 when writing the first DTOs.
- Step 1.3: called Shared "domain". It holds contracts (DTOs), not the domain; entities stay on the Server.

- Step 1.4: called `AddServiceDefaults()` after `Build()`. Compiles, but the service collection is read-only after `Build()`. Same rule as 1.1; third time this split has come up.

## Open questions

(none yet)

## Session notes

- Aspire is 17.0.1 here: `AddProject<Projects.X>` is obsolete; use `AddDotnetProject(name, path)`. No AppHost→project reference needed.

- 2026-12-05: Plan written ([development-plan.md](development-plan.md)). Phase 0 done, commit `8e26407`. Machine checked: SDKs 10.0.404 and 11.0.100, Podman 5.7.1 machine running. `dotnet ef` not found on PATH; the local tool manifest in step 0.4 fixes that.
