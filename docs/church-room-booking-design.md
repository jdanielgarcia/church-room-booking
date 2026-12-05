# Church Room Booking — Design

This app lets church Members request a Room for a time slot on behalf of a Group. An Admin approves or rejects each request, and anyone can see the full schedule on a public website. It is also a learning project for C#, .NET 10, ASP.NET Core, Blazor and PostgreSQL. It is a single ASP.NET Core host that does three jobs: it serves a Minimal API, it serves a Blazor WebAssembly client for signed-in users, and it renders a static server-side Public Calendar. PostgreSQL stores the data, and an exclusion constraint in the database makes double-booking impossible. Local development runs under .NET Aspire. Production is a Docker deployment on a 1 GB VPS in Singapore, with nightly off-site `pg_dump` backups.

## Terms

| Term | Definition | Avoid |
|---|---|---|
| **Room** | A bookable space in the church building, such as the sanctuary, fellowship hall or a classroom. | space, venue, resource |
| **Booking** | A request to use one Room for one time slot. It always has a Booking Status. | reservation, event, request |
| **Booking Status** | `Pending`, then `Approved` or `Rejected`. `Pending` or `Approved` can become `Cancelled`. | state, stage |
| **Booking Series** | A set of weekly Bookings for one Room, created together from one form. They share a `SeriesId` and must have an end date (52 weeks at most). | recurring booking, recurrence, repeat |
| **Member** | A signed-in user who submits Bookings, once an Admin has approved their account. | user, customer, requester |
| **Admin** | A user who approves or rejects Bookings and manages Rooms and Member accounts. | manager, moderator, staff |
| **Group** | The church ministry or team a Booking is for (for example "Youth Ministry"). The Booker types it as free text on the Booking. | team, ministry, organization, club |
| **Booker** | The one Member who submitted a Booking on behalf of a Group. | owner, requester, organizer |
| **Church Time Zone** | The single configured time zone in which all Booking times are entered and displayed. Storage is UTC. | local time, server time |
| **Public Calendar** | The schedule of Bookings across all Rooms, visible to anyone without signing in. | public view, schedule page |

## Why

In the author's words: build a "church room booking system built in c#, .net, blazor, postgresql", as "a learning project for me in developing .net/C# systems and .asp if applicable."

There are two goals, and they pull in different directions. One is a booking system a real church can use. The other is the most learning about modern .NET and ASP.NET Core. When the two conflicted, the design picked the option that teaches more, as long as it stays correct.

Further requirements came out of the interview:

- Only Members can request Bookings.
- Every Room's schedule is public on the website.
- A Booking is always made by one person on behalf of a Group.
- The Booker's name is displayed next to the Group name.
- The church is in the Philippines, so hosting should be cheap and close by.

## Locked decisions

Ratings use four axes: **User experience**, **Correctness** (works as intended, fits the system, maintainable), **Risk** (what can go wrong and how badly, including lock-in) and **Learning value** (how much it teaches about .NET and ASP.NET Core). Learning value replaced the usual running-cost axis because teaching .NET is the project's main goal. Where cost decided a question, that is said explicitly.

### 1. Hosting model: Blazor WebAssembly client + Minimal API in one ASP.NET Core host

**Decision:** Use the .NET 10 `Blazor Web App` template with the Interactive WebAssembly render mode. The same ASP.NET Core host exposes a Minimal API under `/api/...`, and the WebAssembly client calls it with `HttpClient`.

| Option | User experience | Correctness | Risk | Learning value |
|---|---|---|---|---|
| A. Interactive Server (SignalR circuit, components call EF Core directly) | good | good | mixed | mixed |
| **B. Interactive WebAssembly + Minimal API (chosen)** | mixed | good | mixed | good |
| C. Static SSR with forms, interactivity only where needed | mixed | good | good | mixed |
| D. Interactive Auto | good | mixed | poor | good |

**Why B:** The author asked to learn ASP.NET as well as Blazor. B is the only option that forces a real HTTP API: Minimal API endpoints, DTOs, validation, status codes, authorization on endpoints, and `HttpClient` on the client. Its weak points:

- **User experience:** a few MB of WebAssembly download on the first visit. The public page avoids this; see routine choice Q16.
- **Risk:** two projects, with auth crossing a client/server boundary.

Moving from B to A later is easy. Moving from A to B means writing the API you skipped.

**Rejected:**
- **A** is faster to build and feels snappier, but the API layer never exists, so half the ASP.NET learning disappears.
- **C** is the safest, but most of the app (Booking forms, the calendar, the Admin queue) wants interactivity.
- **D** teaches the most, but code runs in two places and is the hardest to debug for a first .NET project.

### 2. Sign-in: ASP.NET Core Identity with local accounts

**Decision:** ASP.NET Core Identity with local email and password accounts, roles `Member` and `Admin`, and cookie authentication. Identity tables live in PostgreSQL via EF Core.

| Option | User experience | Correctness | Risk | Learning value |
|---|---|---|---|---|
| **A. Identity, local accounts, roles, cookie auth (chosen)** | mixed | good | mixed | good |
| B. External login only (Google or Microsoft via OIDC) | good | good | mixed | mixed |
| C. No Member accounts; public request form, Admin-only sign-in | good | mixed | mixed | poor |

**Why A:** It is the stock ASP.NET Core answer and teaches what every .NET job uses: user and role tables, cookie auth, `[Authorize]` and policies, and password hashing done for you. Identity already has an external-logins table, so Google sign-in can be added later without a schema change. Its weak points:

- **User experience:** one more password for church members.
- **Risk:** the app owns password reset and email confirmation, which need an email sender (see Q11).

**Rejected:**
- **B** shuts out members who have no Google or Microsoft account, and it teaches less about Identity itself.
- **C** contradicts the definition of a Member, and leaves no way for a person to see or cancel their own Bookings.

### 3. Double-booking rule: Pending and Approved both hold the slot, enforced by a PostgreSQL exclusion constraint

**Decision:** A Booking in `Pending` or `Approved` status blocks its Room for its time range. The database enforces this:

```sql
CREATE EXTENSION IF NOT EXISTS btree_gist;

ALTER TABLE bookings
  ADD CONSTRAINT bookings_no_overlap
  EXCLUDE USING gist (room_id WITH =, during WITH &&)
  WHERE (status IN ('Pending', 'Approved'));
```

`during` is a `tstzrange` column. The constraint goes into an EF Core migration as raw SQL (`migrationBuilder.Sql(...)`). The API catches the Postgres exclusion violation (SQLSTATE `23P01`) and returns `409 Conflict` as ProblemDetails.

| Option | User experience | Correctness | Risk | Learning value |
|---|---|---|---|---|
| A. Only Approved blocks; overlapping Pending allowed, Admin picks | mixed | good | good | mixed |
| **B. Pending + Approved block, PostgreSQL exclusion constraint (chosen)** | good | good | mixed | good |
| C. Pending + Approved block, C# query-before-insert check | good | poor | poor | mixed |

**Why B:** First come, first served is what people expect. The Member sees "slot taken" at once, not days later when an Admin rejects. The rule lives in the database, so double-booking is impossible even when two requests arrive at the same moment. It also teaches raw SQL in EF Core migrations and how to map a database error to an HTTP status.

Its weak point is **risk**: a forgotten Pending Booking holds the slot until an Admin acts, so Admins need a clear Pending queue. Q25 also chose not to email Admins about new submissions, so the queue page carries the whole burden. See Risks.

**Rejected:**
- **A** lets Members believe they have a slot they may lose.
- **C** looks identical, but two simultaneous requests can both pass the check, so it fails under concurrency.

### 4. Booking times: UTC in `tstzrange`, displayed in one Church Time Zone

**Decision:** Store every Booking's time range as UTC in a `tstzrange` column. All times are entered and displayed in the configured Church Time Zone (for example `Asia/Manila`), whatever zone the browser is in.

| Option | User experience | Correctness | Risk | Learning value |
|---|---|---|---|---|
| **A. UTC storage, single Church Time Zone display (chosen)** | good | good | good | good |
| B. UTC storage, display in each browser's local zone | mixed | mixed | mixed | mixed |
| C. Wall-clock `tsrange` with no zone | good | mixed | poor | poor |

**Why A:** "Sunday 9:00" means 9:00 at the church, not 9:00 wherever the browser happens to be. UTC storage keeps range comparisons in the exclusion constraint correct. Npgsql maps `tstzrange` to `NpgsqlRange<DateTime>` with `DateTimeKind.Utc`. The client converts with `TimeZoneInfo`, and the WebAssembly runtime ships time zone data by default. A is best on every axis.

The Philippines has no daylight saving, so DST edge cases do not bite today. The design stays correct if the configured zone ever does observe DST.

**Rejected:**
- **B** shows wrong hours to anyone whose device is in another zone.
- **C** cannot represent instants unambiguously, and breaks under DST.

### 5. Recurring Bookings: Booking Series expanded into real rows

**Decision:** One form creates a Booking Series: up to 52 weekly Bookings for one Room, sharing a `SeriesId` and with a required end date. All rows are inserted in one transaction. If any occurrence violates the exclusion constraint, the whole series is rejected and the response names the clashing dates.

| Option | User experience | Correctness | Risk | Learning value |
|---|---|---|---|---|
| A. No recurrence in v1 | poor | good | good | mixed |
| **B. Booking Series: N real rows, one transaction, all-or-nothing (chosen)** | good | good | mixed | good |
| C. Store an RRULE, expand when the calendar is read | good | poor | poor | mixed |

**Why B:** Weekly groups (small groups, choir practice, Sunday school) are most of a church's Bookings. Without recurrence the app misses its main use case. Expanding into real rows keeps the exclusion constraint doing all the work. It also teaches EF Core transactions and bulk inserts. All-or-nothing means one clash cannot leave half a series booked.

Its weak point is **risk**: editing or cancelling "this and all following" needs its own rules. Q20 settled that, and Q21 forbids time and Room edits. A series must also end, because rows cannot go on forever, hence the 52-week cap.

**Rejected:**
- **A** forces people to enter 40 Tuesdays by hand, so they won't use the app.
- **C** lets every occurrence escape the exclusion constraint, which breaks the core invariant.

### 6. Group: free text on each Booking

**Decision:** Each Booking has a required free-text `GroupName` that the Booker types, for example "Youth Ministry". There is no Group table and no Member-to-Group link. Any approved Member can book on behalf of any Group name.

| Option | User experience | Correctness | Risk | Learning value |
|---|---|---|---|---|
| **A. Free-text group name on each Booking (chosen)** | mixed | poor | mixed | poor |
| B. Admin-managed Group list; Member picks from a dropdown | good | good | mixed | good |
| C. Admin-managed Groups + Member-to-Group link controlling who may book for which Group | good | good | good | good |

**Why A:** The author chose A over the interview's recommendation (C). It is the simplest model: one column and no extra Admin screens. Its weak points:

- **Correctness:** rated poor because nothing stops "Youth", "Youth Ministry" and "youth min." from all appearing for the same group. Nothing stops a Member from booking under a Group they don't belong to.
- **Learning value:** rated poor because it skips the many-to-many relationship lesson.

Mitigations available without changing the model:
- Trim and length-limit the field.
- Suggest previously used Group names with an HTML `<datalist>` filled from `SELECT DISTINCT group_name`.

Upgrading to B later is a migration: create the `groups` table from the distinct names, then add a foreign key.

**Rejected:**
- **B** adds an Admin-managed list the author did not want to maintain.
- **C** adds a join entity and an approval screen for who may book for which Group. It was recommended because "booked by single persons upon approval" might have meant per-Group approval. The author's choice settles that approval is per account (Q13), not per Group.

### 7. Production hosting: Docker on a 1 GB VPS in Singapore

**Decision:** The app runs as a Docker image on a small Linux VPS in Singapore, which has good latency from the Philippines. Late-2026 figures: Vultr about $5/month, DigitalOcean about $6/month for 1 GB. Next to the app run PostgreSQL in a container and Caddy as the reverse proxy, which provides automatic HTTPS. GitHub Actions builds the image, runs the tests (Testcontainers) and deploys.

| Option | User experience | Correctness | Risk | Learning value |
|---|---|---|---|---|
| A. Not yet; local only until the app works end to end | — | good | good | mixed |
| **B. Docker on a Singapore VPS, Postgres container, Caddy, nightly `pg_dump` (chosen)** | good | good | mixed | good |
| C. Azure in Southeast Asia: App Service/Container Apps + Azure Database for PostgreSQL | good | good | good | good |
| D. Neon free-plan Postgres + a free-tier app host | mixed | mixed | mixed | mixed |

**Why B:** Cost decided this one, and cost is not on the axes. No provider has a Philippines region or peso billing; all bill in USD. The VPS is about $5–6/month. Azure in Southeast Asia comes to roughly $30–40/month: managed Postgres B1ms alone is about $19/month for compute in Southeast Asia, roughly 50% above US East, plus storage. The VPS also teaches what every deployment runs on: a Docker image, Linux, a reverse proxy and CI/CD.

Its weak point is **risk**: you own the database, its backups, OS updates and disk space. Q26 (backups) and the disk-hygiene rules under Routine choices close most of that gap.

**Rejected:**
- **A** only postpones the decision.
- **C** is best on every rated axis, with managed backups and patching, but costs several times as much.
- **D** is nearly free, but brings cold starts (Neon scales to zero after 5 minutes idle) and free-tier rules that can change.
- **Hetzner** was considered and dropped for this region. Its Singapore plans start near $29/month.

Sources consulted on 2026-12-05 (third-party trackers; check provider pages before buying): [ServerSearcher](https://www.serversearcher.com/servers/answers/cheapest-vps-in-sg-singapore/), [Initech](https://initech.global/vps-singapore.php), [Spare Cores B1ms](https://sparecores.com/database/azure/Standard_B1ms), [Bytebase B1ms](https://www.bytebase.com/dbcost/azure-flexible/instance/B1ms/), [Neon free plan FAQ](https://neon.com/faqs/free-plan-limits-and-quotas).

### 8. Backups: nightly `pg_dump` to off-site object storage

**Decision:** A small cron container on the VPS runs `pg_dump` every night. It pipes the output through `gzip` and streams it straight to off-site object storage, either Cloudflare R2 or Backblaze B2 (free tier; verify current limits when setting up). Nothing is kept on the VPS disk. A lifecycle rule on the bucket deletes objects older than 30 days. Do the restore once on the development machine under Aspire, before going live.

| Option | User experience | Correctness | Risk | Learning value |
|---|---|---|---|---|
| **A. Nightly `pg_dump` → R2/B2, 30-day retention, tested restore (chosen)** | — | good | good | good |
| B. VPS provider snapshots only | — | mixed | mixed | poor |
| C. No backups | — | poor | poor | poor |

**Why A:** A `pg_dump` file is a consistent copy of just the data, and restores on any machine with Postgres. Off-site storage means losing the VPS account does not also lose the backups. A is best on every rated axis. The remaining weakness is procedural: an untested backup is only a hope, so the restore drill is part of the decision.

**Rejected:**
- **B** copies the whole disk and can catch Postgres mid-write. It also lives with the same provider. It is fine as an extra (about $1/month) but not as the only backup.
- **C** puts the church's whole calendar at risk from a single disk failure or a bad `DELETE`.

## Routine choices

- **Solution layout (Q4):** Three projects from the template: `Server` (the ASP.NET Core host), `Client` (Blazor WebAssembly) and `Shared` (DTOs). Server code lives in feature folders (`Features/Bookings`, `Features/Rooms`, `Features/Members`). Each folder holds that feature's endpoints (`app.MapGroup("/api/bookings")`), logic and queries. The `DbContext` is used directly, with no repository layer. Aspire adds `AppHost` and `ServiceDefaults` projects (Q23). Clean Architecture was rejected as interfaces-with-one-implementation ceremony at this size.
- **Testing (Q5):** xUnit integration tests through `WebApplicationFactory`, against a real PostgreSQL that Testcontainers starts in Docker. The key test: two overlapping Bookings, and the second returns 409. EF InMemory and SQLite were rejected because neither has exclusion constraints, `tstzrange` or Postgres error codes.
- **UI components (Q6):** Bootstrap from the template. The day/week calendar grid (Rooms against hours) is a hand-built Blazor component that takes its data as a parameter, so it renders both in WebAssembly and in static SSR (Q16). It teaches component parameters, `EventCallback` and render fragments. If the grid becomes a slog, Radzen's Scheduler can be added for that one page.
- **Validation (Q7):** DataAnnotations on the DTOs in `Shared`. The server uses .NET 10's built-in Minimal API validation (`builder.Services.AddValidation()`). The client uses `DataAnnotationsValidator` in `EditForm`. Cross-field rules (end after start, duration limits) go in `IValidatableObject` on the same DTO.
- **API errors (Q8):** ProblemDetails (RFC 9457) everywhere: `builder.Services.AddProblemDetails()`, plus `TypedResults.Problem` and `TypedResults.ValidationProblem`. One client helper reads ProblemDetails and shows the message.
- **Email (Q11):** One `IEmailSender` implementation using MailKit over SMTP. Locally, mail goes to a Mailpit container started by Aspire. In production it goes to any SMTP provider (Gmail, Microsoft 365, Postmark and others). Identity uses the same sender for email confirmation and password reset.
- **Series approval (Q12):** An Admin can approve or reject a whole Booking Series in one action (`POST /api/series/{id}/approve` runs `ExecuteUpdateAsync` over the series' Pending rows). The Admin can still reject or cancel any single occurrence through the per-Booking endpoints. No new Booking Status values.
- **Becoming a Member (Q13):** Registration is open, but a new account has no role and cannot submit Bookings until an Admin approves it once, which adds the `Member` role. This guards against strangers blocking slots with Pending Bookings. The first Admin is seeded at startup from config (`Seed:AdminEmail`).
- **Who can book and who can see (Q14):** Only Members can request Bookings. Every Room's schedule is public on the Public Calendar.
- **Public Calendar contents (Q15):** It shows Approved and Pending Bookings, with Pending marked "requested". Each entry shows Room, time, title, Group name and Booker. Every Booking must name its Group. The booking form should tell Members that titles, Group names and their name are public.
- **Public Calendar rendering (Q16):** A static server-rendered page. It queries the database on the server and returns plain HTML. Week navigation uses ordinary links (`?week=2026-12-07`) with enhanced navigation. Visitors download no WebAssembly. The same calendar component is used here and in the signed-in app.
- **Rooms (Q17):** Admin pages to create and edit Rooms (name, description, capacity). A Room is deactivated, never deleted. Inactive Rooms accept no new Bookings, and their history is kept. Build this first as the end-to-end practice slice: entity, migration, endpoints, form, validation.
- **Booker name on the Public Calendar (Q19):** Shown in full to everyone, for example "Youth Ministry · Maria Gonzalez". This overrides Q15's original option of hiding names from signed-out visitors.
- **Cancellation (Q20):** The Booker can cancel their own Pending or Approved Bookings any time before they start: either one occurrence, or every remaining occurrence of a series (`ExecuteUpdateAsync` on `SeriesId` where start > now). An Admin can cancel any Booking. Cancelled rows fall out of the exclusion constraint's `WHERE`, so the slot frees at once. Authorization is resource-based (Booker or Admin).
- **Editing (Q21):** Room and time cannot be edited; cancel and submit a new Booking instead. The title and Group name text can be edited any time.
- **Booking limits (Q22):** Duration only: 30 minutes to 12 hours, in 15-minute steps, bound from `appsettings.json` via `IOptions<BookingRules>`. There is no booking window, no minimum notice and no bookable-hours rule. The 52-week cap on a Booking Series still applies.
- **Local development (Q23):** .NET Aspire. An AppHost declares PostgreSQL, Mailpit and the web app, starts them with one run, injects connection strings, and provides the dashboard with OpenTelemetry logs, traces and metrics. Locally, startup migration (`Database.MigrateAsync()`) is fine for convenience.
- **Emails sent (Q25):** One only: the Booker is emailed when their Booking or Booking Series is Approved or Rejected, one email per series, not per occurrence. No Admin notification on new submissions. No email when an Admin cancels or rejects an already-Approved occurrence. No reminders.
- **Production migrations (Q27):** GitHub Actions builds an EF Core migration bundle (`dotnet ef migrations bundle`). The bundle runs on the VPS as a one-off step before the new app container starts, and a failed migration stops the deploy. The running app does not need permission to change the schema.
- **VPS size and memory (Q28):** The 1 GB plan (about $5–6/month), with:
  - a 1 GB swap file
  - `mem_limit` set on the app container (.NET respects container limits)
  - DATAS-enabled Server GC by default; set `DOTNET_gcServer=0` (Workstation GC) if memory is tight

  Expected use: app 150–250 MB, Postgres 100–200 MB (default `shared_buffers` 128 MB), Caddy about 30 MB, OS about 200 MB. Resize to the 2 GB plan if `docker stats` or the Aspire memory graph sits near the limit.
- **Disk hygiene on the VPS (Q26 thread):**
  - Backups never touch the local disk.
  - Each deploy ends with `docker image prune -f`.
  - Docker's json-file log driver is capped at `max-size: 10m` and `max-file: 3`.

## Verified facts

- The project repository contained only `CONTEXT.md` at the start: the domain glossary (Room, Booking, Booking Status, Member, Admin) and the rule that every Booking starts `Pending` and only an Admin moves it to `Approved` or `Rejected`. Everything in this document builds on that glossary.
- .NET 10 is the current LTS. Its Minimal APIs include built-in DataAnnotations validation (`AddValidation()`).
- No provider considered has a Philippines region or peso billing. Singapore is the nearest region for all of them.
- Late-2026 prices from third-party trackers (see the sources under decision 7):
  - 1 GB Singapore VPS: Vultr about $5/month, DigitalOcean about $6/month.
  - Hetzner Singapore: starts near $29/month.
  - Azure PostgreSQL B1ms in Southeast Asia: about $19/month compute only, roughly 50% above US East; storage about $0.115/GB-month.
  - One tracker flags B1ms as planned for retirement.
- Neon's free plan: 1 GB storage per project and 100 CU-hours per project. It scales to zero after 5 minutes idle.

## Risks

- **Stale Pending Bookings block slots.** Pending holds the slot (decision 3), and no email tells Admins about new submissions (Q25). Admins must check the Pending queue regularly. Mitigations: make the Admin home page the Pending queue, with counts and oldest-first sorting. If slots sit blocked, reopen Q25 option C (email Admins on submission).
- **Public names.** Booker full names, Group names and titles are on a public web page and can be indexed by search engines (Q19). Some groups, such as a recovery meeting, may not want that. The booking form must say so. A per-Booking "private" flag, or the "Maria G." format, is a small later change in the calendar DTO.
- **Free-text Groups drift.** The same group appears under several spellings, and anyone approved can book under any Group name (decision 6). Mitigate with `<datalist>` suggestions. Upgrade to an Admin-managed Group table if reporting or accountability per Group is ever needed.
- **Self-managed database.** The VPS (decision 7) puts backups, OS patching and disk space on you. Backups only count once a restore has been tested. Enable unattended security upgrades on the VPS.
- **1 GB memory ceiling.** Under a burst, swapping makes pages slow rather than broken. Watch memory and resize when needed.
- **Silent Admin cancellations.** No email goes out when an Admin cancels or rejects an already-Approved occurrence (Q25 option B was not chosen). A Booker could turn up for a Booking that no longer exists. Mitigation: show cancellations clearly on the Booker's "My Bookings" page, or reopen Q25 option B.
- **WebAssembly first load.** Signed-in users download a few MB on their first visit (decision 1). The Public Calendar avoids this through static SSR.
- **Aspire churn.** Aspire moves fast, and breaking changes in its tooling can block local development. Plain `docker-compose` is the fallback.
- **Pricing figures** come from third-party trackers and will drift. Verify on provider pages before buying.

## Deferred

None. No question was deferred during the interview. Options deliberately left out of v1, and what would bring each back:

- **External login (Google or Microsoft):** members asking for it. Identity's external-logins table makes it additive.
- **Booking window and minimum notice (Q22 A/B), bookable hours (Q22 D):** abuse or mistakes such as Bookings years ahead or late-night requests.
- **Admin emails on submission and cancellation notices (Q25 B/C), day-before reminders (Q25 D):** see Risks. Reminders need a `BackgroundService` with send-once tracking.
- **Editing time or Room on a Booking (Q21 B):** frequent cancel-and-rebook complaints.
- **Managed Group list (decision 6, options B and C):** Group name drift, or a need for per-Group permissions.
- **Managed hosting (decision 7, option C):** the self-managed database becoming a burden, or budget for about $30–40/month.

## Open threads

- **Q24 (hosting):** the author asked which option is most cost-efficient and whether any has regional pricing in the Philippines. The answer (USD everywhere, Singapore nearest, VPS cheapest) moved the recommendation from Azure to the VPS, which was then chosen. Closed.
- **Q26 (backups):** the author raised "garbage collection" on a limited server. The answer covers backup retention, Docker images and logs, and .NET GC memory. It led to Q28 (VPS size). Closed.

No discussion ended without a decision.
