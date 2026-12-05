# Development Plan

How to build the church room booking system in small, runnable steps. Design decisions are settled in [church-room-booking-design.md](church-room-booking-design.md); terms come from [CONTEXT.md](../CONTEXT.md). Progress is tracked in [learning-log.md](learning-log.md).

## How to use this plan

- You write the code. Each step takes 10–30 minutes and ends with something you run.
- At the end of a step: run it, ask for a review, commit.
- At the end of a phase: answer the check questions without looking anything up. Wrong answers go into the learning log as weak spots.
- Phase 3 sets the testing pattern. Every phase after it adds tests the same way, so a phase isn't finished until its tests pass.
- Version-specific APIs (Aspire, .NET 10 validation, EF Core 10) change fast. Check Microsoft Learn before relying on a snippet from memory or an old blog post.

## Target layout

```
church-room-booking/
├── global.json
├── ChurchRoomBooking.slnx
├── dotnet-tools.json               # local tools (dotnet-ef 10)
├── src/
│   ├── ChurchRoomBooking/              # Server: ASP.NET Core host, Minimal API, static SSR pages
│   │   └── Features/{Rooms,Bookings,Members}/
│   ├── ChurchRoomBooking.Client/       # Blazor WebAssembly
│   ├── ChurchRoomBooking.Shared/       # DTOs + DataAnnotations
│   ├── ChurchRoomBooking.AppHost/      # Aspire
│   └── ChurchRoomBooking.ServiceDefaults/
└── tests/
    └── ChurchRoomBooking.Tests/        # xUnit + WebApplicationFactory + Testcontainers
```

---

## Phase 0 — Environment

**Goal:** a repo that always builds with .NET 10, even though .NET 11 is installed too.

| # | Step | Run |
|---|---|---|
| 0.1 | Check the SDKs, Podman and the C# Dev Kit in VS Code. | `dotnet --list-sdks`, `podman machine list` |
| 0.2 | Add `global.json` pinning SDK `10.0.404` with `rollForward: latestFeature`. | `dotnet --version` prints `10.0.404` |
| 0.3 | `dotnet new gitignore`. | `git status` |
| 0.4 | Local tool manifest plus `dotnet-ef` 10.x. | `dotnet tool run dotnet-ef --version` |
| 0.5 | First commit (design docs, glossary, config files). | `git log` |

**Concepts:** SDK versus runtime, how `global.json` picks an SDK, roll-forward, global versus local tools.

**Check:** Why does `dotnet new` pick .NET 11 without `global.json`? What breaks if `dotnet-ef` is 11 while EF Core is 10?

---

## Phase 1 — Solution skeleton

**Goal:** the template app running under Aspire, with the dashboard open.

| # | Step | Run |
|---|---|---|
| 1.1 | `dotnet new blazor` with WebAssembly interactivity, per-page placement (not global), into `src/`. Read both `Program.cs` files line by line. | `dotnet run`, open the site |
| 1.2 | Create the solution (`dotnet new sln`, which writes `.slnx` on the .NET 10 SDK) and add the projects. | `dotnet build` at the root |
| 1.3 | `Shared` class library, referenced by both Server and Client. Move nothing yet. | `dotnet build` |
| 1.4 | Aspire `AppHost` + `ServiceDefaults`. Wire `AddServiceDefaults()` into the Server. Set `ASPIRE_CONTAINER_RUNTIME=podman`. | Run the AppHost, tour the dashboard: resources, logs, traces |
| 1.5 | Find each render mode in the template: which pages are static SSR, which run in WebAssembly, and why. Change the Counter page's render mode and watch what happens. | Browser dev tools, Network tab |
| 1.6 | Add a setting to `appsettings.json`, override it with user secrets, read it through `IConfiguration`. | Log the value at startup |

**Concepts:** the generic host and `WebApplication`, the DI container and service lifetimes (singleton, scoped, transient), configuration providers and their order, user secrets, render modes, project references.

**Check:** A page has no `@rendermode`. Where does its HTML come from, and can a button on it run C#? Why is a scoped service a bad fit for something registered as a singleton?

---

## Phase 2 — Rooms, the first vertical slice

**Goal:** an Admin page (no auth yet) to list, create, edit and deactivate Rooms, persisted in Postgres.

| # | Step | Run |
|---|---|---|
| 2.1 | Postgres in the AppHost (`AddPostgres(...).AddDatabase(...)`), `.WithReference(...)` on the Server. | Dashboard shows Postgres healthy |
| 2.2 | Npgsql EF Core package, `AppDbContext`, `Room` entity (Id, Name, Description, Capacity, IsActive). Use snake_case naming. | `dotnet build` |
| 2.3 | First migration. Read the generated C# before applying it. Apply it on startup (`MigrateAsync`, local only). | `psql` or DBeaver: `\d rooms` |
| 2.4 | `Features/Rooms/RoomEndpoints.cs`: `MapGroup("/api/rooms")`, GET list and GET by id with `TypedResults`. | `curl` or a `.http` file |
| 2.5 | DTOs in `Shared` (`RoomDto`, `CreateRoomRequest`) with DataAnnotations. `AddValidation()` + `AddProblemDetails()`. POST and PUT. Confirm that validation runs for DTOs from the `Shared` assembly. | Send a bad request, read the 400 ProblemDetails |
| 2.6 | Deactivate endpoint (`POST /api/rooms/{id}/deactivate`), no DELETE. | `.http` file |
| 2.7 | Client: Rooms list page calling the API with `HttpClient`. | Browser |
| 2.8 | Client: create/edit form using `EditForm` + `DataAnnotationsValidator`, sharing the DTOs. One helper that reads ProblemDetails and shows the message. | Submit an invalid form, then a valid one |

**Concepts:** `DbContext` lifetime (scoped), change tracking, migrations and the model snapshot, `async`/`await` for I/O, DTOs versus entities, `TypedResults` and `Results<T1,T2>`, HTTP status codes, ProblemDetails, `EditForm`.

**Check:** Why return a `RoomDto` and not the `Room` entity? What does `SaveChangesAsync` actually send to Postgres after you change one property on a tracked entity?

---

## Phase 3 — Integration tests

**Goal:** `dotnet test` starts a real Postgres in a container and tests the Rooms endpoints through HTTP.

| # | Step | Run |
|---|---|---|
| 3.1 | xUnit project in `tests/`, referencing the Server. Make `Program` visible to tests. | `dotnet test` (empty) |
| 3.2 | A fixture with Testcontainers PostgreSQL (`IAsyncLifetime`) and `WebApplicationFactory<Program>` pointed at it. | Watch the container start in Podman Desktop |
| 3.3 | Tests: create a Room, then get it back; invalid create returns 400; deactivate. | `dotnet test` green |
| 3.4 | Break one endpoint on purpose and watch the test fail. Then fix it. | `dotnet test` red, then green |

**Concepts:** test fixtures and shared containers, `IAsyncLifetime`, `WebApplicationFactory` and overriding configuration, why EF InMemory and SQLite would lie here (no exclusion constraints, no `tstzrange`, no Postgres error codes).

**Check:** Why one container per test class (or collection) instead of one per test? What does `WebApplicationFactory` replace, and what does it leave real?

---

## Phase 4 — Identity and roles

**Goal:** people can register and sign in, an Admin approves them, and endpoints enforce roles.

| # | Step | Run |
|---|---|---|
| 4.1 | Identity on EF Core (`IdentityDbContext`), migration. | `psql`: the `asp_net_*` tables |
| 4.2 | Cookie auth; register, sign-in and sign-out endpoints or pages. | Register in the browser, find the cookie |
| 4.3 | `Member` and `Admin` roles. Seed the first Admin from `Seed:AdminEmail` at startup. | Sign in as the seeded Admin |
| 4.4 | New accounts get no role. Admin page plus endpoint to approve a pending account (adds `Member`). | Approve a test user |
| 4.5 | Authorization policies (`AdminOnly`, `MemberOnly`); lock the Rooms write endpoints to Admin. | `.http` file without the cookie returns 401 |
| 4.6 | Auth state in the WebAssembly client: `AuthorizeView`, nav that changes with the role. | Browser as Admin, as Member, signed out |
| 4.7 | Tests: an anonymous request gets 401, a Member writing Rooms gets 403, an Admin succeeds. Add a test helper that signs in as a given role. | `dotnet test` |

**Concepts:** authentication versus authorization, claims and `ClaimsPrincipal`, cookies shared by the client and the server, `RequireAuthorization` and policies, 401 versus 403, password hashing done by Identity.

**Check:** Why does the role check have to live on the server endpoint even though the client hides the button? What is inside the auth cookie?

---

## Phase 5 — Bookings and the double-booking rule

**Goal:** a Member submits a Booking; overlapping Pending or Approved Bookings of the same Room are impossible.

| # | Step | Run |
|---|---|---|
| 5.1 | `BookingStatus` enum stored as text. `Booking` entity: RoomId, `During` (`NpgsqlRange<DateTime>`, UTC), Title, GroupName, BookerId, Status, SeriesId (nullable). Migration. | `psql`: `during` is `tstzrange` |
| 5.2 | Raw-SQL migration: `btree_gist` extension plus the `bookings_no_overlap` exclusion constraint. | Insert two overlapping rows in `psql` and read the error |
| 5.3 | `BookingRules` options bound from `appsettings.json`; `IValidatableObject` on the request DTO for end-after-start, 30 min–12 h, 15-minute steps. | `.http` with a bad duration returns 400 |
| 5.4 | Church Time Zone setting. The API takes wall-clock times in the Church Time Zone and converts them to UTC with `TimeZoneInfo`. | Store 09:00 Manila, see 01:00 UTC in `psql` |
| 5.5 | `POST /api/bookings` (Members only, active Rooms only). Catch `PostgresException` with SQLSTATE `23P01` and return 409 ProblemDetails. | Book the same slot twice |
| 5.6 | Client booking form: Room picker, date and times, Group name with `<datalist>` suggestions, and a note that titles, Group names and Booker names are public. | Browser |
| 5.7 | Tests: two overlapping Bookings give 201 then 409; touching ranges (10–11, 11–12) both succeed; a Cancelled Booking frees the slot; bad durations give 400. | `dotnet test` |

**Concepts:** database constraints versus application checks, race conditions, range types and `[)` bounds, UTC versus wall-clock time, `DateTimeKind`, the options pattern, mapping exceptions to HTTP status codes.

**Check:** Two requests for the same slot arrive in the same millisecond. Walk through what happens with a query-before-insert check, then with the exclusion constraint. Why does 10:00–11:00 not clash with 11:00–12:00?

---

## Phase 6 — Calendar component

**Goal:** a reusable day/week grid (Rooms against hours) that takes its data as a parameter.

| # | Step | Run |
|---|---|---|
| 6.1 | `CalendarDto` in `Shared` (Rooms, Bookings in the Church Time Zone). `GET /api/calendar?week=`. | `.http` |
| 6.2 | `Calendar.razor` in a project both the Server and the Client can use, taking the DTO as a `[Parameter]`. Static layout first (CSS grid). | Render it on a test page |
| 6.3 | Place Bookings in the grid; style Pending ("requested") apart from Approved. | Browser |
| 6.4 | `EventCallback` for clicking an empty slot or a Booking; a `RenderFragment` for the Booking cell's content. | Click handlers log in the browser console |
| 6.5 | Use it in the signed-in app: click an empty slot to open the booking form with Room and time prefilled. | Browser |

**Concepts:** component parameters, one-way data flow, `EventCallback`, `RenderFragment`, the component lifecycle (`OnParametersSet`), when Blazor re-renders.

**Check:** Why does the component take data as a parameter instead of calling `HttpClient` itself? What triggers a re-render after an `EventCallback`?

---

## Phase 7 — Public Calendar

**Goal:** anyone can see the schedule with no sign-in and no WebAssembly download.

| # | Step | Run |
|---|---|---|
| 7.1 | Static SSR page in the Server project at `/` or `/calendar`, querying `AppDbContext` directly. | View source: plain HTML |
| 7.2 | Reuse `Calendar.razor`. Week navigation with `?week=2026-12-07` links (`[SupplyParameterFromQuery]`). | Click through weeks; Network tab shows no `.wasm` |
| 7.3 | Show Group and Booker name ("Youth Ministry · Maria Gonzalez"); Pending marked "requested". | Browser, signed out |
| 7.4 | Test: GET the page signed out, assert the HTML contains an Approved Booking and leaves out a Cancelled one. | `dotnet test` |

**Concepts:** static SSR versus interactive rendering, enhanced navigation, why the public page skips WebAssembly, querying in a page versus through the API.

**Check:** Why is it fine for this page to use `AppDbContext` directly while the WebAssembly client must go through the API?

---

## Phase 8 — Booking Series, approval, cancellation

**Goal:** weekly series, the Admin Pending queue, and cancellation by the Booker or an Admin.

| # | Step | Run |
|---|---|---|
| 8.1 | `POST /api/series`: expand into up to 52 weekly rows sharing a `SeriesId`, insert in one transaction. One clash rolls everything back, and the 409 names the clashing dates. | Create a series over an existing Booking |
| 8.2 | Admin Pending queue as the Admin home page: oldest first, with counts. | Browser as Admin |
| 8.3 | Approve and reject a single Booking; approve and reject a whole series with `ExecuteUpdateAsync`. | `psql` after each action |
| 8.4 | Cancel: one occurrence, or every remaining occurrence of a series (start > now). Resource-based authorization: the Booker or an Admin. | Cancel as the Booker, then try as another Member (403) |
| 8.5 | "My Bookings" page for the Booker, cancellations shown clearly. Edit title and Group name only. | Browser |
| 8.6 | Tests: a series with one clash inserts nothing; series approval; another Member cannot cancel (403); cancelling frees the slot. | `dotnet test` |

**Concepts:** transactions and `BeginTransactionAsync`, all-or-nothing writes, bulk updates that skip change tracking, `IAuthorizationService` and resource-based handlers.

**Check:** What would go wrong if the series inserted rows one `SaveChangesAsync` at a time without a transaction? Why can't a policy alone decide whether someone may cancel a Booking?

---

## Phase 9 — Email

**Goal:** real emails locally through Mailpit; account confirmation, password reset, and the approval or rejection notice to the Booker.

| # | Step | Run |
|---|---|---|
| 9.1 | Mailpit in the AppHost. | Mailpit UI from the dashboard |
| 9.2 | `IEmailSender` implemented with MailKit, SMTP settings from configuration. | Send a test mail, see it in Mailpit |
| 9.3 | Identity email confirmation and password reset through that sender. | Register, confirm by link, reset a password |
| 9.4 | Email the Booker when a Booking or series is Approved or Rejected: one email per series. | Approve a series, count the mails |
| 9.5 | Tests: replace `IEmailSender` with a fake that records messages; assert one email per series. | `dotnet test` |

**Concepts:** abstractions at system boundaries (the one place an interface earns its keep), per-environment configuration, replacing services in tests.

**Check:** Why is an interface right for the email sender when the design rejects repositories?

---

## Phase 10 — Production

**Goal:** the app live on a Singapore VPS with HTTPS, automated deploys and a backup you have restored.

| # | Step | Run |
|---|---|---|
| 10.1 | Multi-stage Dockerfile. | `podman build`, `podman run` against a local Postgres |
| 10.2 | EF Core migration bundle. | Run the bundle against an empty database |
| 10.3 | `compose.yaml`: app (`mem_limit`, capped logs), Postgres, Caddy. | `podman compose up` locally |
| 10.4 | GitHub Actions: build, test (Testcontainers), build image, build bundle. | Green workflow run |
| 10.5 | VPS: create it, add a 1 GB swap file, unattended upgrades, Docker, firewall, DNS. | `ssh`, `free -h` |
| 10.6 | Deploy job: push image, run migrations (stop on failure), restart app, `docker image prune -f`. | Site live on HTTPS |
| 10.7 | Nightly `pg_dump | gzip` to R2 or B2, 30-day lifecycle rule. | Object appears in the bucket |
| 10.8 | Restore drill: restore last night's dump under Aspire and browse the data. | The app runs on restored data |

**Concepts:** image layers and multi-stage builds, environment-variable configuration, CI/CD, schema changes before code changes, .NET GC in containers, backups you have actually restored.

**Check:** Why run migrations as a separate step instead of `MigrateAsync` at startup in production? How do you know your backup works?

---

## After v1

Deferred items and what brings each back are listed under **Deferred** in the design doc. Pick one only after Phase 10 is live.
