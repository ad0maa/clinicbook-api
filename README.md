# ClinicBook

A doctors' clinic appointment-booking REST API — a .NET 10 learning project.

## Stack

ASP.NET Core Web API (controllers) · EF Core + Npgsql · Postgres · xUnit + NSubstitute + Testcontainers · Swagger

## Architecture

Clean-architecture layering: `Domain` (entities) ← `Application` (services, business rules, repository interfaces) ← `Infrastructure` (EF Core implementations) ← `Api` (controllers, DI, middleware).

## Business rules

1. Slot generation — availability computed from working hours minus booked appointments
2. No double-booking a doctor (enforced under Serializable transactions)
3. Appointments must fit working hours and align to the doctor's slot grid
4. A patient cannot have two overlapping appointments
5. Cancellation allowed up to 24 hours before the appointment
6. No booking in the past

## Running

```bash
createdb clinicbook
dotnet ef database update -p src/ClinicBook.Infrastructure -s src/ClinicBook.Api
dotnet run --project src/ClinicBook.Api
```

Swagger UI: `http://localhost:<port>/swagger`

## Tests

```bash
dotnet test
```

Unit tests run anywhere; the integration tests need Docker running (Testcontainers spins up Postgres).

## Design docs

- Spec: `docs/superpowers/specs/2026-07-24-clinic-booking-api-design.md`
- Plan: `docs/superpowers/plans/2026-07-24-clinicbook-api.md`
