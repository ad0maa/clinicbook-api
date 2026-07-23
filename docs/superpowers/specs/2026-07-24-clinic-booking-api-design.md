# ClinicBook — Doctors' Clinic Appointment API (Design)

**Date:** 2026-07-24
**Status:** Approved
**Goal:** Learning-first .NET backend project

## Purpose

A learning project to build real, job-relevant .NET skills — the stack that
appears consistently in Melbourne .NET job ads: ASP.NET Core Web API, EF Core,
layered ("clean") architecture, dependency injection, and automated testing.

The domain is a doctors' clinic appointment system: patients book appointments
with doctors based on the doctors' working hours. It is deliberately a toy
domain — no real health records are stored (a free-text "reason" field is as
medical as it gets).

Portfolio value is a bonus, not the driver. Optimise for touching and
understanding the framework, not for polish.

## Stack

- .NET 10 (current LTS) — the SDK is not yet installed (only 8.0.302 is
  present), so installing it is the first implementation step
- ASP.NET Core Web API with controllers (the enterprise norm, rather than
  minimal APIs)
- EF Core with Npgsql against local Postgres
- xUnit for tests; Testcontainers for integration tests
- Swagger UI is the "frontend" — no client app

## Architecture

One solution, five projects — standard clean-architecture layering:

| Project | Contents | Depends on |
|---|---|---|
| `ClinicBook.Domain` | Entities, domain rules | nothing |
| `ClinicBook.Application` | Services (business logic), DTOs, repository **interfaces** | Domain |
| `ClinicBook.Infrastructure` | EF Core `DbContext`, Npgsql config, migrations, repository **implementations** | Application, Domain |
| `ClinicBook.Api` | Controllers, DI wiring, middleware, Swagger | Application, Infrastructure |
| `ClinicBook.Tests` | xUnit unit + integration tests | all |

Data flow: Controller → Application service → repository interface → EF Core →
Postgres. Controllers stay thin; all rules live in Application/Domain so they
are unit-testable without a database.

## Domain model

- **Doctor** — name, specialty (e.g. GP, physio), appointment duration in
  minutes (e.g. 15 or 30)
- **WorkingHours** — per doctor: day of week, start time, end time. A doctor
  can have multiple blocks per day (e.g. morning and afternoon around lunch)
- **Patient** — name, email (unique), date of birth
- **Appointment** — doctor, patient, start time, end time, status
  (Booked / Cancelled / Completed), reason (free text)

## Business rules

1. **Slot generation** — `GET /doctors/{id}/slots?date=...` computes available
   slots from the doctor's working hours minus existing appointments. Pure
   logic, the unit-testing centrepiece.
2. **No double-booking a doctor** — two appointments for the same doctor cannot
   overlap. Enforced transactionally (concurrency handling is a deliberate
   learning goal).
3. **Appointments must fit working hours** and align to the doctor's slot grid.
4. **A patient cannot have two overlapping appointments**, even with different
   doctors.
5. **Cancellation** allowed up to 24 hours before the appointment start;
   cancelling frees the slot.
6. **No booking in the past.**

## API surface

- CRUD: doctors (including working hours), patients
- `GET /doctors/{id}/slots?date=` — available slots for a day
- `POST /appointments` — book
- `POST /appointments/{id}/cancel` — cancel
- List appointments by doctor or by patient

## Technical choices

- DTO records with manual mapping — no AutoMapper; learn what mapping is first
- DataAnnotations validation to start; FluentValidation is a natural later swap
- Global exception-handling middleware returning RFC 7807 ProblemDetails;
  business-rule violations map to 409/422
- Built-in `ILogger` for logging

## Testing

- **Unit tests** on Application services with faked repositories — cover slot
  generation and every business rule
- **Integration tests** with `WebApplicationFactory` + Testcontainers spinning
  up real Postgres (requires Docker running; fall back to a local test
  database if Docker is unavailable)

## Build order

1. Solution scaffold, Domain entities, `DbContext` + first migration,
   Doctors/Patients CRUD
2. Working hours, slot generation, and Appointments with all business rules —
   unit tests written alongside
3. Hardening: exception middleware, validation, integration tests
4. **Phase 2 (out of scope for this spec):** JWT auth with receptionist/admin
   vs patient roles

## Out of scope

- Authentication/authorisation (phase 2)
- Any client/frontend app
- Real medical data, reminders/notifications, payments, recurring
  appointments, multi-clinic support
