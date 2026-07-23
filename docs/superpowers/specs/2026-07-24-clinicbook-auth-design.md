# ClinicBook Phase 2 — Authentication & Authorization (Design)

**Date:** 2026-07-24
**Status:** Approved
**Depends on:** `2026-07-24-clinic-booking-api-design.md` (phase 1, complete and merged)

## Purpose

Add JWT authentication and role-based authorization to the ClinicBook API.
Phase 1 deliberately left the API anonymous; this phase closes it, and covers
the auth topics that come up in nearly every .NET interview: ASP.NET Core
Identity, JWT bearer tokens, claims, `[Authorize]` policies, and secret
configuration.

Learning-first, as with phase 1. Scope is one phase of work, not a platform.

## Stack additions

- `Microsoft.AspNetCore.Identity.EntityFrameworkCore` — user store
- `Microsoft.AspNetCore.Authentication.JwtBearer` — token validation
- `System.IdentityModel.Tokens.Jwt` — token creation
- Swashbuckle bearer-token configuration so Swagger UI can authenticate

## Architecture

ASP.NET Core Identity lives entirely in **Infrastructure**. The Domain and
Application layers never reference Identity types — this is the constraint that
keeps the phase-1 layering intact.

Three new abstractions in `Application/Abstractions`:

| Abstraction | Purpose | Implemented in |
|---|---|---|
| `IIdentityService` | Register a user, verify credentials | Infrastructure (wraps `UserManager<ApplicationUser>`) |
| `ITokenService` | Build a signed JWT from a user's id, email and roles | Infrastructure |
| `ICurrentUser` | `UserId`, `PatientId`, `IsAdmin` for the calling request | Api (over `IHttpContextAccessor`) |

`ClinicBookDbContext` changes to inherit `IdentityDbContext<ApplicationUser>`,
so Identity's tables join the existing schema — one context, one migration, and
registration can create the user and the Patient in a single transaction.
`ApplicationUser : IdentityUser` adds no properties; it exists so the model can
be extended later without a migration of base types.

## Data model changes

- `Patient` gains `string? UserId` — a plain string, so Domain stays
  Identity-free. Null means "no login yet" (an admin-entered walk-in).
- One new migration, `AddIdentity`, creating the seven Identity tables and the
  `Patients.UserId` column.

## Roles

Two roles, seeded at startup: `Admin` and `Patient`.

## Registration and account linking

`POST /api/auth/register` accepts name, email, password, date of birth. It:

1. Creates the `ApplicationUser` and assigns the `Patient` role
2. Links to an **existing unlinked Patient** with that email if one exists
   (the walk-in an admin already entered), otherwise creates a new Patient
3. Returns a JWT, so registering logs you in

Steps 1–2 run inside one transaction via the existing `IUnitOfWork`. If a
Patient with that email exists and is **already linked** to another user,
registration fails with 409.

`POST /api/auth/login` accepts email and password and returns a JWT plus its
expiry. Invalid credentials return 401 with a generic message — never
distinguishing "no such user" from "wrong password".

## Admin seeding

A startup seeder, idempotent and safe to run on every boot:

1. Creates the `Admin` and `Patient` roles if absent
2. Creates the admin user from configuration (`Seed:AdminEmail`,
   `Seed:AdminPassword`) if that email has no account, and assigns `Admin`

There is no endpoint that grants the Admin role — seeding is the only path.

## Token contents

A JWT signed with HMAC-SHA256, 60-minute lifetime, carrying:

- `sub` — the Identity user id
- `email`
- `role` — one entry per role
- `patientId` — the linked Patient's id, omitted for the admin

`patientId` in the token means ownership checks need no extra database read to
identify the caller.

## Authorization rules

Role checks are declarative attributes on controllers. Ownership checks live in
Application services (see "Where ownership checks live" below).

| Endpoint | Rule |
|---|---|
| `POST/PUT/DELETE /api/doctors` | Admin only |
| `GET /api/doctors`, `GET /api/doctors/{id}`, `GET /api/doctors/{id}/slots` | Any authenticated user |
| `GET /api/doctors/{id}/appointments` | Admin only |
| `GET /api/patients`, `POST /api/patients`, `DELETE /api/patients/{id}` | Admin only |
| `GET /api/patients/{id}`, `PUT /api/patients/{id}` | Own record, or admin |
| `GET /api/patients/{id}/appointments` | Own record, or admin |
| `POST /api/appointments` | Patient may book only for themselves; admin may book for anyone |
| `POST /api/appointments/{id}/cancel` | Own appointment, or admin |
| `POST /api/auth/register`, `POST /api/auth/login` | Anonymous |

## Where ownership checks live

Ownership ("is this record mine?") cannot be answered from the token alone —
it requires loading the record. Those checks go in the **Application services**,
next to the existing business rules, using injected `ICurrentUser`:

```csharp
if (!currentUser.IsAdmin && appointment.PatientId != currentUser.PatientId)
    throw new ForbiddenException("You can only cancel your own appointments.");
```

Rationale: the ownership rules here are uniformly "mine, or I'm admin". Keeping
them beside the 24-hour rule means one method tells the whole story of what is
allowed, controllers stay thin, and the checks unit-test with a fake
`ICurrentUser` exactly as the existing rules test with `FixedClock`.

ASP.NET Core resource-based `AuthorizationHandler`s were considered and
rejected for this phase: they separate authorization from business logic more
cleanly, but require the controller to load entities in order to authorize
them, duplicating work the service already does. That ceremony earns its keep
with complex or multi-resource authorization, which this API does not have.

## Error handling

`ForbiddenException` is added to `Application/Exceptions.cs` and mapped to 403
in the existing `ApiExceptionHandler`. Unauthenticated requests return 401 from
the JWT middleware. Both statuses use the existing ProblemDetails shape.

## Configuration and secrets

The repository is public, so no secret is committed. The JWT signing key and
the seeded admin password come from user-secrets in development:

```bash
dotnet user-secrets set "Jwt:Key" "<32+ char key>" --project src/ClinicBook.Api
dotnet user-secrets set "Seed:AdminPassword" "<password>" --project src/ClinicBook.Api
```

`appsettings.json` holds only non-secret values: `Jwt:Issuer`, `Jwt:Audience`,
`Jwt:ExpiryMinutes`, `Seed:AdminEmail`. Startup fails immediately with a clear
message if `Jwt:Key` is missing or shorter than 32 characters. Integration
tests supply a fixed key through configuration override.

## Testing

**Unit tests**

- `TokenService` emits the expected `sub`, `email`, `role` and `patientId` claims
- `AppointmentService.BookAsync` throws `ForbiddenException` when a patient
  books for a different patient
- `AppointmentService.BookAsync` allows an admin to book for any patient
- `AppointmentService.CancelAsync` throws `ForbiddenException` for another
  patient's appointment, and allows an admin
- `PatientService` ownership checks behave the same way

Ownership tests use a `FakeCurrentUser` test double, mirroring `FixedClock`.

**Integration tests**

- Register → login → book, end-to-end
- Request with no token returns 401
- Patient calling an admin endpoint returns 403
- Patient cancelling another patient's appointment returns 403
- Registration links to a pre-existing unlinked Patient with the same email
- Login with wrong password returns 401

The existing phase-1 integration tests all require a token now. `ApiFactory`
gains helpers — `CreateAdminClientAsync()` and `CreatePatientClientAsync()` —
that register/log in and attach the bearer header, rather than each test
building its own auth.

## Build order

1. Identity plumbing: packages, `ApplicationUser`, `IdentityDbContext`,
   `Patient.UserId`, `AddIdentity` migration, role/admin seeding
2. Token issuance: `ITokenService`, `IIdentityService`, `AuthController`
   (register + login), JWT middleware, Swagger bearer support
3. Role authorization: `[Authorize]` attributes across existing controllers,
   `ForbiddenException` → 403, update phase-1 integration tests to authenticate
4. Ownership authorization: `ICurrentUser`, service-level checks, unit tests
5. Integration tests for the auth matrix

## Out of scope

- Refresh tokens, token revocation, rotation
- Password reset, email confirmation, MFA
- External/social login providers
- A Doctor or Receptionist role (Admin and Patient only)
- Any client or frontend application
- Rate limiting and account lockout tuning (Identity defaults stand)
