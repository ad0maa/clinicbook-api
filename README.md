# ClinicBook

A doctors' clinic appointment-booking REST API — a .NET 10 learning project.

## Stack

ASP.NET Core Web API (controllers) · EF Core + Npgsql · Postgres · ASP.NET Core Identity + JWT · xUnit + NSubstitute + Testcontainers · Swagger

## Architecture

Clean-architecture layering: `Domain` (entities) ← `Application` (services, business rules, repository interfaces) ← `Infrastructure` (EF Core implementations) ← `Api` (controllers, DI, middleware).

## Business rules

1. Slot generation — availability computed from working hours minus booked appointments
2. No double-booking a doctor (enforced under Serializable transactions)
3. Appointments must fit working hours and align to the doctor's slot grid
4. A patient cannot have two overlapping appointments
5. Cancellation allowed up to 24 hours before the appointment
6. No booking in the past

## Authentication

JWT bearer tokens with ASP.NET Core Identity. Two roles:

- **Admin** — manages doctors and patients, sees all appointments, can book and cancel on anyone's behalf. Seeded at startup; there is no endpoint that grants this role.
- **Patient** — self-registers, books and cancels only their own appointments.

Every endpoint except `/api/auth/register` and `/api/auth/login` requires a bearer token. Role checks are `[Authorize(Roles = "Admin")]` attributes on controllers; ownership checks ("is this record mine?") live in the Application services alongside the other business rules.

Registering links to an existing unlinked patient record with the same email, so an admin-entered walk-in keeps their history when they later create a login.

### Required secrets

Both come from user-secrets — never `appsettings.json`, since this repo is public:

```bash
dotnet user-secrets set "Jwt:Key" "<at least 32 characters>" --project src/ClinicBook.Api
dotnet user-secrets set "Seed:AdminPassword" "<admin password>" --project src/ClinicBook.Api
```

Startup fails immediately with a clear message if `Jwt:Key` is missing or too short.

## Running

```bash
createdb clinicbook
dotnet ef database update -p src/ClinicBook.Infrastructure -s src/ClinicBook.Api
dotnet run --project src/ClinicBook.Api
```

Swagger UI: `http://localhost:<port>/swagger` — use the **Authorize** button and paste the token from `/api/auth/login`.

## Tests

```bash
dotnet test
```

Unit tests run anywhere; the integration tests need Docker running (Testcontainers spins up Postgres).

## Design docs

- Phase 1 spec: `docs/superpowers/specs/2026-07-24-clinic-booking-api-design.md`
- Phase 1 plan: `docs/superpowers/plans/2026-07-24-clinicbook-api.md`
- Phase 2 (auth) spec: `docs/superpowers/specs/2026-07-24-clinicbook-auth-design.md`
- Phase 2 (auth) plan: `docs/superpowers/plans/2026-07-24-clinicbook-auth.md`
