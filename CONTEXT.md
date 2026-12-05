# Church Room Booking — Domain Glossary

Shared language for this project. Code names should match these terms. Full design: [docs/church-room-booking-design.md](docs/church-room-booking-design.md).

## Terms

- **Room** — A bookable space in the church building (sanctuary, fellowship hall, classroom). Deactivated, never deleted.
- **Booking** — A request to use one Room for a time slot, on behalf of a Group. Has a Status.
- **Booking Status** — `Pending` → `Approved` | `Rejected`. `Pending` or `Approved` → `Cancelled`.
- **Booking Series** — Weekly Bookings for one Room created together, sharing a `SeriesId`; ends within 52 weeks.
- **Member** — Signed-in user, approved once by an Admin, who submits Bookings.
- **Admin** — User who approves or rejects Bookings and manages Rooms and Members.
- **Group** — Free-text name of the ministry or team a Booking is for.
- **Booker** — The Member who submitted a Booking.
- **Church Time Zone** — The one zone all times are entered and shown in; stored as UTC.
- **Public Calendar** — Every Room's Approved and Pending Bookings, visible without signing in.

## Rules

- Every Booking starts `Pending`. Only an Admin moves it to `Approved` or `Rejected`.
- `Pending` and `Approved` Bookings of the same Room may not overlap (PostgreSQL exclusion constraint).
- A Booking Series is created all-or-nothing: one clash rejects the whole series.
- The Booker or an Admin can cancel before start; Room and time are never edited.
- Duration: 30 minutes to 12 hours, in 15-minute steps.
