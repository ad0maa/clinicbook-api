# ClinicBook Phase 2 — Auth Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add JWT authentication and role + ownership authorization to the ClinicBook API, per `docs/superpowers/specs/2026-07-24-clinicbook-auth-design.md`.

**Architecture:** ASP.NET Core Identity lives in Infrastructure; Domain and Application never reference Identity types. Three abstractions (`IIdentityService`, `ITokenService`, `ICurrentUser`) keep the phase-1 layering intact. Role checks are `[Authorize]` attributes on controllers; ownership checks live in Application services beside the existing business rules.

**Tech Stack:** .NET 10, ASP.NET Core Identity + EF Core, JWT bearer, xUnit + NSubstitute + Testcontainers.

## Global Constraints

- The repo is **public** — no secret in `appsettings.json`. `Jwt:Key` and `Seed:AdminPassword` come from user-secrets; tests override via configuration.
- Domain and Application projects must not reference any `Microsoft.AspNetCore.Identity` type. `Patient.UserId` is a plain `string?`.
- Token lifetime 60 minutes, HMAC-SHA256, claims: `sub`, `email`, `role` (one per role), `patientId` (omitted for admin).
- Roles are exactly `Admin` and `Patient`. No endpoint grants `Admin` — seeding only.
- Errors: `ForbiddenException` → 403; unauthenticated → 401; both as ProblemDetails.
- Commit symbols: ✨ feature, 🐛 bugfix, ♻️ refactor, 🪓 removal.
- Branch: `feature/clinicbook-auth`. All `dotnet` commands need `export PATH="$HOME/.dotnet:$PATH"`.

---

### Task 1: Identity plumbing + seeding

**Files:**
- Create: `src/ClinicBook.Infrastructure/Identity/ApplicationUser.cs`, `src/ClinicBook.Infrastructure/Identity/IdentitySeeder.cs`
- Modify: `src/ClinicBook.Domain/Patient.cs`, `src/ClinicBook.Infrastructure/ClinicBookDbContext.cs`, `src/ClinicBook.Api/Program.cs`, `src/ClinicBook.Api/appsettings.json`
- Create (generated): `src/ClinicBook.Infrastructure/Migrations/*_AddIdentity.cs`

**Interfaces:**
- Consumes: phase-1 `ClinicBookDbContext`, `Patient`
- Produces: `ApplicationUser : IdentityUser`; `ClinicBookDbContext : IdentityDbContext<ApplicationUser>`; `Patient.UserId` (`string?`); `IdentitySeeder.SeedAsync(IServiceProvider, CancellationToken)` creating roles `Admin`/`Patient` and the configured admin user

- [ ] **Step 1: Add the Identity package**

```bash
dotnet add src/ClinicBook.Infrastructure package Microsoft.AspNetCore.Identity.EntityFrameworkCore
```

- [ ] **Step 2: Add `UserId` to Patient**

In `src/ClinicBook.Domain/Patient.cs`, add below `DateOfBirth`:

```csharp
    /// <summary>Identity user id once this patient registers a login. Null for admin-entered walk-ins.</summary>
    public string? UserId { get; set; }
```

- [ ] **Step 3: Write ApplicationUser**

`src/ClinicBook.Infrastructure/Identity/ApplicationUser.cs`:

```csharp
using Microsoft.AspNetCore.Identity;

namespace ClinicBook.Infrastructure.Identity;

/// <summary>Adds nothing today; exists so the user model can grow without changing base types.</summary>
public class ApplicationUser : IdentityUser;
```

- [ ] **Step 4: Make the DbContext an IdentityDbContext**

In `src/ClinicBook.Infrastructure/ClinicBookDbContext.cs`, change the usings and declaration:

```csharp
using ClinicBook.Domain;
using ClinicBook.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Infrastructure;

public class ClinicBookDbContext(DbContextOptions<ClinicBookDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
```

and add `base.OnModelCreating(modelBuilder);` as the **first** line of `OnModelCreating` (Identity's own configuration must run). In the `Patient` entity block add:

```csharp
            b.Property(p => p.UserId).HasMaxLength(450);
            b.HasIndex(p => p.UserId).IsUnique().HasFilter("\"UserId\" IS NOT NULL");
```

- [ ] **Step 5: Write the seeder**

`src/ClinicBook.Infrastructure/Identity/IdentitySeeder.cs`:

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClinicBook.Infrastructure.Identity;

public static class IdentitySeeder
{
    public const string AdminRole = "Admin";
    public const string PatientRole = "Patient";

    /// <summary>Idempotent: safe to run on every boot.</summary>
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        foreach (var role in new[] { AdminRole, PatientRole })
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole(role));

        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return; // nothing configured: skip rather than fail

        if (await users.FindByEmailAsync(email) is not null)
            return;

        var admin = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await users.CreateAsync(admin, password);
        if (!result.Succeeded)
            throw new InvalidOperationException(
                "Admin seeding failed: " + string.Join("; ", result.Errors.Select(e => e.Description)));

        await users.AddToRoleAsync(admin, AdminRole);
    }
}
```

- [ ] **Step 6: Register Identity and run the seeder**

In `src/ClinicBook.Api/Program.cs` add `using ClinicBook.Infrastructure.Identity;` and `using Microsoft.AspNetCore.Identity;`, then after the DbContext registration:

```csharp
builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ClinicBookDbContext>();
```

and after `var app = builder.Build();`:

```csharp
await IdentitySeeder.SeedAsync(app.Services);
```

In `src/ClinicBook.Api/appsettings.json` add the non-secret half:

```json
  "Seed": {
    "AdminEmail": "admin@clinicbook.local"
  },
```

- [ ] **Step 7: Migration**

```bash
dotnet ef migrations add AddIdentity -p src/ClinicBook.Infrastructure -s src/ClinicBook.Api
dotnet ef database update -p src/ClinicBook.Infrastructure -s src/ClinicBook.Api
```

Expected: `Done.` Verify with `psql clinicbook -c '\dt'` — `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles` etc. now exist.

- [ ] **Step 8: Set the admin password secret and verify seeding**

```bash
dotnet user-secrets init --project src/ClinicBook.Api
dotnet user-secrets set "Seed:AdminPassword" "Admin123!pass" --project src/ClinicBook.Api
```

Run the API, then confirm the admin exists:

```bash
psql clinicbook -c 'SELECT "Email" FROM "AspNetUsers";'
```

Expected: one row, `admin@clinicbook.local`.

- [ ] **Step 9: Build, test, commit**

Run: `dotnet build && dotnet test` — expected: build clean, 30 tests pass (phase-1 tests are unaffected; nothing is protected yet).

```bash
git add -A
git commit -m "✨ Add ASP.NET Core Identity with role and admin seeding"
```

---

### Task 2: Token issuance + auth endpoints

**Files:**
- Create: `src/ClinicBook.Application/Abstractions/ITokenService.cs`, `src/ClinicBook.Application/Abstractions/IIdentityService.cs`, `src/ClinicBook.Application/Auth/AuthDtos.cs`, `src/ClinicBook.Application/Auth/AuthService.cs`
- Create: `src/ClinicBook.Infrastructure/Identity/JwtTokenService.cs`, `src/ClinicBook.Infrastructure/Identity/IdentityService.cs`
- Create: `src/ClinicBook.Api/Controllers/AuthController.cs`
- Modify: `src/ClinicBook.Api/Program.cs`, `src/ClinicBook.Api/appsettings.json`
- Test: `tests/ClinicBook.Tests/AuthServiceTests.cs`

**Interfaces:**
- Consumes: Task 1's `ApplicationUser`, roles, `Patient.UserId`; phase-1 `IPatientRepository`, `IUnitOfWork`, `ConflictException`
- Produces: `ITokenService.CreateToken(string userId, string email, IEnumerable<string> roles, Guid? patientId) : (string Token, DateTime ExpiresAt)`; `IIdentityService` with `CreateUserAsync(string email, string password, string role) : Task<string>` (returns user id), `FindUserIdByEmailAsync(string email)`, `CheckPasswordAsync(string email, string password) : Task<bool>`, `GetRolesAsync(string userId) : Task<IList<string>>`; `AuthService.RegisterAsync(RegisterRequest)` / `LoginAsync(LoginRequest)` returning `AuthResponse(string Token, DateTime ExpiresAt, string Email, Guid? PatientId)`

- [ ] **Step 1: Add JWT packages**

```bash
dotnet add src/ClinicBook.Api package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add src/ClinicBook.Infrastructure package System.IdentityModel.Tokens.Jwt
```

- [ ] **Step 2: Write the abstractions and DTOs**

`src/ClinicBook.Application/Abstractions/ITokenService.cs`:

```csharp
namespace ClinicBook.Application.Abstractions;

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateToken(
        string userId, string email, IEnumerable<string> roles, Guid? patientId);
}
```

`src/ClinicBook.Application/Abstractions/IIdentityService.cs`:

```csharp
namespace ClinicBook.Application.Abstractions;

public interface IIdentityService
{
    Task<string?> FindUserIdByEmailAsync(string email, CancellationToken ct = default);
    Task<string> CreateUserAsync(string email, string password, string role, CancellationToken ct = default);
    Task<bool> CheckPasswordAsync(string email, string password, CancellationToken ct = default);
    Task<IList<string>> GetRolesAsync(string userId, CancellationToken ct = default);
}
```

`src/ClinicBook.Application/Auth/AuthDtos.cs`:

```csharp
using System.ComponentModel.DataAnnotations;

namespace ClinicBook.Application.Auth;

public record RegisterRequest
{
    [Required, MaxLength(100)]
    public required string Name { get; init; }

    [Required, EmailAddress, MaxLength(320)]
    public required string Email { get; init; }

    [Required, MinLength(8)]
    public required string Password { get; init; }

    public required DateOnly DateOfBirth { get; init; }
}

public record LoginRequest
{
    [Required, EmailAddress]
    public required string Email { get; init; }

    [Required]
    public required string Password { get; init; }
}

public record AuthResponse(string Token, DateTime ExpiresAt, string Email, Guid? PatientId);
```

- [ ] **Step 3: Write the failing AuthService tests**

`tests/ClinicBook.Tests/AuthServiceTests.cs`:

```csharp
using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using ClinicBook.Application.Auth;
using ClinicBook.Domain;
using NSubstitute;

namespace ClinicBook.Tests;

public class AuthServiceTests
{
    private readonly IIdentityService _identity = Substitute.For<IIdentityService>();
    private readonly ITokenService _tokens = Substitute.For<ITokenService>();
    private readonly IPatientRepository _patients = Substitute.For<IPatientRepository>();
    private readonly AuthService _service;

    public AuthServiceTests()
    {
        _service = new AuthService(
            _identity, _tokens, _patients, new AppointmentServiceTests.ImmediateUnitOfWork());
        _tokens.CreateToken(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IEnumerable<string>>(), Arg.Any<Guid?>())
            .Returns(("token", new DateTime(2026, 8, 1, 12, 0, 0)));
        _identity.CreateUserAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("user-1");
        _identity.GetRolesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(["Patient"]);
    }

    private static RegisterRequest Registration() => new()
    {
        Name = "Alex Smith",
        Email = "alex@example.com",
        Password = "Password1!",
        DateOfBirth = new DateOnly(1990, 5, 1),
    };

    [Fact]
    public async Task RegisterAsync_creates_user_and_patient_when_email_is_new()
    {
        _patients.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns((Patient?)null);

        var response = await _service.RegisterAsync(Registration());

        await _patients.Received(1).AddAsync(
            Arg.Is<Patient>(p => p!.Email == "alex@example.com" && p.UserId == "user-1"),
            Arg.Any<CancellationToken>());
        Assert.Equal("token", response.Token);
    }

    [Fact]
    public async Task RegisterAsync_links_existing_unlinked_patient()
    {
        var existing = new Patient
        {
            Id = Guid.NewGuid(),
            Name = "Alex Smith",
            Email = "alex@example.com",
            UserId = null,
        };
        _patients.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns(existing);

        var response = await _service.RegisterAsync(Registration());

        Assert.Equal("user-1", existing.UserId);
        await _patients.Received(1).UpdateAsync(existing, Arg.Any<CancellationToken>());
        await _patients.DidNotReceive().AddAsync(Arg.Any<Patient>(), Arg.Any<CancellationToken>());
        Assert.Equal(existing.Id, response.PatientId);
    }

    [Fact]
    public async Task RegisterAsync_rejects_email_already_linked_to_another_user()
    {
        _patients.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>())
            .Returns(new Patient { Id = Guid.NewGuid(), Name = "Alex", Email = "alex@example.com", UserId = "someone-else" });

        await Assert.ThrowsAsync<ConflictException>(() => _service.RegisterAsync(Registration()));
    }

    [Fact]
    public async Task RegisterAsync_rejects_email_that_already_has_an_account()
    {
        _identity.FindUserIdByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns("existing-user");

        await Assert.ThrowsAsync<ConflictException>(() => _service.RegisterAsync(Registration()));
    }

    [Fact]
    public async Task LoginAsync_returns_token_for_valid_credentials()
    {
        _identity.FindUserIdByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns("user-1");
        _identity.CheckPasswordAsync("alex@example.com", "Password1!", Arg.Any<CancellationToken>()).Returns(true);
        _patients.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns((Patient?)null);

        var response = await _service.LoginAsync(new LoginRequest { Email = "alex@example.com", Password = "Password1!" });

        Assert.Equal("token", response.Token);
    }

    [Fact]
    public async Task LoginAsync_throws_Unauthorized_for_wrong_password()
    {
        _identity.FindUserIdByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns("user-1");
        _identity.CheckPasswordAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        await Assert.ThrowsAsync<UnauthorizedException>(
            () => _service.LoginAsync(new LoginRequest { Email = "alex@example.com", Password = "wrong" }));
    }

    [Fact]
    public async Task LoginAsync_throws_Unauthorized_for_unknown_email()
    {
        _identity.FindUserIdByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((string?)null);

        await Assert.ThrowsAsync<UnauthorizedException>(
            () => _service.LoginAsync(new LoginRequest { Email = "nobody@example.com", Password = "whatever" }));
    }
}
```

- [ ] **Step 4: Run tests to verify they fail**

Run: `dotnet test --filter "FullyQualifiedName~AuthServiceTests"`
Expected: compile error — `AuthService` and `UnauthorizedException` do not exist.

- [ ] **Step 5: Add UnauthorizedException**

Append to `src/ClinicBook.Application/Exceptions.cs`:

```csharp
public class UnauthorizedException(string message) : Exception(message);
public class ForbiddenException(string message) : Exception(message);
```

- [ ] **Step 6: Implement AuthService**

`src/ClinicBook.Application/Auth/AuthService.cs`:

```csharp
using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;

namespace ClinicBook.Application.Auth;

public class AuthService(
    IIdentityService identity,
    ITokenService tokens,
    IPatientRepository patients,
    IUnitOfWork unitOfWork)
{
    private const string PatientRole = "Patient";

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        if (await identity.FindUserIdByEmailAsync(request.Email, ct) is not null)
            throw new ConflictException($"An account already exists for {request.Email}.");

        var existing = await patients.GetByEmailAsync(request.Email, ct);
        if (existing is not null && existing.UserId is not null)
            throw new ConflictException($"An account already exists for {request.Email}.");

        Patient patient = null!;
        string userId = null!;

        // User creation and patient linking must both succeed or neither should.
        await unitOfWork.ExecuteSerializableAsync(async token =>
        {
            userId = await identity.CreateUserAsync(request.Email, request.Password, PatientRole, token);

            if (existing is not null)
            {
                existing.UserId = userId;
                await patients.UpdateAsync(existing, token);
                patient = existing;
            }
            else
            {
                patient = new Patient
                {
                    Id = Guid.NewGuid(),
                    Name = request.Name,
                    Email = request.Email,
                    DateOfBirth = request.DateOfBirth,
                    UserId = userId,
                };
                await patients.AddAsync(patient, token);
            }
        }, ct);

        var roles = await identity.GetRolesAsync(userId, ct);
        var (jwt, expiresAt) = tokens.CreateToken(userId, request.Email, roles, patient.Id);
        return new AuthResponse(jwt, expiresAt, request.Email, patient.Id);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        // Never distinguish "no such user" from "wrong password".
        var userId = await identity.FindUserIdByEmailAsync(request.Email, ct)
            ?? throw new UnauthorizedException("Invalid email or password.");
        if (!await identity.CheckPasswordAsync(request.Email, request.Password, ct))
            throw new UnauthorizedException("Invalid email or password.");

        var roles = await identity.GetRolesAsync(userId, ct);
        var patient = await patients.GetByEmailAsync(request.Email, ct);
        var (jwt, expiresAt) = tokens.CreateToken(userId, request.Email, roles, patient?.Id);
        return new AuthResponse(jwt, expiresAt, request.Email, patient?.Id);
    }
}
```

- [ ] **Step 7: Run tests to verify they pass**

Run: `dotnet test --filter "FullyQualifiedName~AuthServiceTests"`
Expected: 7 passed.

- [ ] **Step 8: Implement the Infrastructure services**

`src/ClinicBook.Infrastructure/Identity/JwtTokenService.cs`:

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ClinicBook.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace ClinicBook.Infrastructure.Identity;

public class JwtTokenService(IConfiguration config) : ITokenService
{
    public const string PatientIdClaim = "patientId";

    public (string Token, DateTime ExpiresAt) CreateToken(
        string userId, string email, IEnumerable<string> roles, Guid? patientId)
    {
        var key = config["Jwt:Key"]
            ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        var expiresAt = DateTime.UtcNow.AddMinutes(config.GetValue("Jwt:ExpiryMinutes", 60));

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId),
            new(JwtRegisteredClaimNames.Email, email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        if (patientId is not null)
            claims.Add(new Claim(PatientIdClaim, patientId.Value.ToString()));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
```

`src/ClinicBook.Infrastructure/Identity/IdentityService.cs`:

```csharp
using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace ClinicBook.Infrastructure.Identity;

public class IdentityService(UserManager<ApplicationUser> users) : IIdentityService
{
    public async Task<string?> FindUserIdByEmailAsync(string email, CancellationToken ct = default) =>
        (await users.FindByEmailAsync(email))?.Id;

    public async Task<string> CreateUserAsync(string email, string password, string role, CancellationToken ct = default)
    {
        var user = new ApplicationUser { UserName = email, Email = email };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new RuleViolationException(string.Join("; ", result.Errors.Select(e => e.Description)));

        await users.AddToRoleAsync(user, role);
        return user.Id;
    }

    public async Task<bool> CheckPasswordAsync(string email, string password, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(email);
        return user is not null && await users.CheckPasswordAsync(user, password);
    }

    public async Task<IList<string>> GetRolesAsync(string userId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId);
        return user is null ? [] : await users.GetRolesAsync(user);
    }
}
```

- [ ] **Step 9: AuthController**

`src/ClinicBook.Api/Controllers/AuthController.cs`:

```csharp
using ClinicBook.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBook.Api.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public class AuthController(AuthService service) : ControllerBase
{
    [HttpPost("register")]
    public Task<AuthResponse> Register(RegisterRequest request, CancellationToken ct) =>
        service.RegisterAsync(request, ct);

    [HttpPost("login")]
    public Task<AuthResponse> Login(LoginRequest request, CancellationToken ct) =>
        service.LoginAsync(request, ct);
}
```

- [ ] **Step 10: Wire JWT middleware, Swagger bearer, and config**

In `src/ClinicBook.Api/appsettings.json` add:

```json
  "Jwt": {
    "Issuer": "ClinicBook",
    "Audience": "ClinicBookApi",
    "ExpiryMinutes": 60
  },
```

In `src/ClinicBook.Api/Program.cs` add usings:

```csharp
using System.Text;
using ClinicBook.Application.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
```

After the Identity registration:

```csharp
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
    throw new InvalidOperationException(
        "Jwt:Key must be configured and at least 32 characters. Set it with: dotnet user-secrets set \"Jwt:Key\" \"<key>\" --project src/ClinicBook.Api");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options => options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.Zero,
    });
builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<ITokenService, JwtTokenService>();
builder.Services.AddScoped<IIdentityService, IdentityService>();
builder.Services.AddScoped<AuthService>();
```

Replace the `AddSwaggerGen()` call with one that understands bearer tokens:

```csharp
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the JWT returned by /api/auth/login.",
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
        }] = Array.Empty<string>(),
    });
});
```

And in the pipeline, **before** `app.MapControllers()`:

```csharp
app.UseAuthentication();
app.UseAuthorization();
```

- [ ] **Step 11: Set the JWT secret**

```bash
dotnet user-secrets set "Jwt:Key" "clinicbook-dev-signing-key-change-me-32+" --project src/ClinicBook.Api
```

- [ ] **Step 12: Smoke test register + login**

Run the API, then:

```bash
curl -s -X POST http://localhost:5188/api/auth/register -H 'Content-Type: application/json' \
  -d '{"name":"Alex Smith","email":"alex@example.com","password":"Password1!","dateOfBirth":"1990-05-01"}'
```

Expected: JSON containing `token`, `expiresAt`, `patientId`. Then log in with the same credentials and expect another token; log in with a wrong password and expect 401.

- [ ] **Step 13: Build, test, commit**

Run: `dotnet build && dotnet test` — expected: clean build, 37 tests pass.

```bash
git add -A
git commit -m "✨ Add JWT token issuance with register and login endpoints"
```

---

### Task 3: Role authorization

**Files:**
- Modify: `src/ClinicBook.Api/ApiExceptionHandler.cs`, `src/ClinicBook.Api/Program.cs`
- Modify: `src/ClinicBook.Api/Controllers/DoctorsController.cs`, `PatientsController.cs`, `AppointmentsController.cs`, `SlotsController.cs`
- Modify: `tests/ClinicBook.Tests/Integration/ApiFactory.cs`, `tests/ClinicBook.Tests/Integration/BookingFlowTests.cs`

**Interfaces:**
- Consumes: `UnauthorizedException`/`ForbiddenException` (Task 2), JWT middleware (Task 2)
- Produces: every non-auth endpoint requires authentication; admin-only endpoints reject `Patient` with 403; `ApiFactory.CreateAdminClientAsync()` and `ApiFactory.CreatePatientClientAsync(string email)` returning authenticated `HttpClient`s

- [ ] **Step 1: Map the new exceptions**

In `src/ClinicBook.Api/ApiExceptionHandler.cs` add two arms to the switch, above the `_ =>` default:

```csharp
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Not authenticated"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Not permitted"),
```

- [ ] **Step 2: Require authentication globally, then opt out**

In `src/ClinicBook.Api/Program.cs`, replace `builder.Services.AddAuthorization();` with:

```csharp
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());
```

Add `using Microsoft.AspNetCore.Authorization;`. `AuthController` already carries `[AllowAnonymous]`, so it stays open. This makes "locked by default" the rule and unauthenticated access the exception.

- [ ] **Step 3: Add role attributes**

`DoctorsController` — add `using Microsoft.AspNetCore.Authorization;` and put `[Authorize(Roles = "Admin")]` on `Create`, `Update`, `Delete` and `GetAppointments`. `GetAll` and `GetById` stay open to any authenticated user.

`PatientsController` — add the same using, then `[Authorize(Roles = "Admin")]` on `GetAll`, `Create` and `Delete`. `GetById`, `Update` and `GetAppointments` stay attribute-free; Task 4 adds their ownership checks.

`SlotsController` and `AppointmentsController` need no attributes — the fallback policy already requires authentication, and Task 4 handles the ownership rules.

- [ ] **Step 4: Give ApiFactory authenticated clients**

In `tests/ClinicBook.Tests/Integration/ApiFactory.cs`, configure test secrets and add client helpers. Replace `ConfigureWebHost` and add the helpers:

```csharp
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:Key", TestJwtKey);
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
    }

    public const string TestJwtKey = "test-signing-key-for-integration-tests-only";
    public const string AdminEmail = "admin@clinicbook.test";
    public const string AdminPassword = "Admin123!pass";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>An HttpClient carrying the seeded admin's bearer token.</summary>
    public Task<HttpClient> CreateAdminClientAsync() => LoginClientAsync(AdminEmail, AdminPassword);

    /// <summary>Registers a fresh patient and returns their authenticated client plus patient id.</summary>
    public async Task<(HttpClient Client, Guid PatientId)> CreatePatientClientAsync(string? email = null)
    {
        email ??= $"patient-{Guid.NewGuid():N}@example.com";
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Test Patient",
            email,
            password = "Password1!pass",
            dateOfBirth = "1990-05-01",
        });
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth.PatientId!.Value);
    }

    private async Task<HttpClient> LoginClientAsync(string email, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }
```

Add usings: `System.Net.Http.Headers`, `System.Net.Http.Json`, `System.Text.Json`, `System.Text.Json.Serialization`, `ClinicBook.Application.Auth`.

- [ ] **Step 5: Update the phase-1 integration tests**

In `BookingFlowTests`, replace the field `private readonly HttpClient _client = factory.CreateClient();` with an async-initialised admin client. Change the class to implement `IAsyncLifetime`:

```csharp
public class BookingFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await factory.CreateAdminClientAsync();

    public Task DisposeAsync() => Task.CompletedTask;
```

All existing test bodies stay as they are — the admin can do everything they previously did anonymously.

- [ ] **Step 6: Run tests**

Run: `dotnet test`
Expected: all pass. If `Full_booking_flow_works_end_to_end` fails on booking, it is because the admin has no `patientId` claim — that is expected and Task 4 formalises it; the admin books *for* a patient, so the test must create a patient via `CreatePatientClientAsync` and pass that id. Adjust the affected tests to obtain patient ids that way.

- [ ] **Step 7: Commit**

```bash
git add -A
git commit -m "✨ Require authentication globally and restrict admin-only endpoints"
```

---

### Task 4: Ownership authorization

**Files:**
- Create: `src/ClinicBook.Application/Abstractions/ICurrentUser.cs`, `src/ClinicBook.Api/CurrentUser.cs`
- Modify: `src/ClinicBook.Application/Appointments/AppointmentService.cs`, `src/ClinicBook.Application/Patients/PatientService.cs`, `src/ClinicBook.Api/Program.cs`
- Test: `tests/ClinicBook.Tests/OwnershipTests.cs`, plus constructor updates in `AppointmentServiceTests.cs` and `AppointmentCancellationTests.cs` and `PatientServiceTests.cs`

**Interfaces:**
- Consumes: `patientId` claim (Task 2), `ForbiddenException` (Task 2)
- Produces: `ICurrentUser { string? UserId; Guid? PatientId; bool IsAdmin; }`; `AppointmentService` and `PatientService` gain an `ICurrentUser` constructor parameter (appended last, so existing argument order is unchanged); `FakeCurrentUser` test double

- [ ] **Step 1: Write the abstraction and its Api implementation**

`src/ClinicBook.Application/Abstractions/ICurrentUser.cs`:

```csharp
namespace ClinicBook.Application.Abstractions;

/// <summary>The authenticated caller, as seen by Application services.</summary>
public interface ICurrentUser
{
    string? UserId { get; }
    Guid? PatientId { get; }
    bool IsAdmin { get; }
}
```

`src/ClinicBook.Api/CurrentUser.cs`:

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ClinicBook.Application.Abstractions;

namespace ClinicBook.Api;

public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public string? UserId => User?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
        ?? User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    public Guid? PatientId =>
        Guid.TryParse(User?.FindFirst("patientId")?.Value, out var id) ? id : null;

    public bool IsAdmin => User?.IsInRole("Admin") ?? false;
}
```

Register it in `Program.cs`: `builder.Services.AddScoped<ICurrentUser, CurrentUser>();`

- [ ] **Step 2: Write the failing ownership tests**

`tests/ClinicBook.Tests/OwnershipTests.cs`:

```csharp
using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using ClinicBook.Application.Appointments;
using ClinicBook.Domain;
using NSubstitute;

namespace ClinicBook.Tests;

public class OwnershipTests
{
    private static readonly DateTime Now = new(2026, 7, 31, 10, 0, 0);
    private static readonly DateTime MondaySlot = new(2026, 8, 3, 9, 0, 0);

    private readonly IDoctorRepository _doctors = Substitute.For<IDoctorRepository>();
    private readonly IPatientRepository _patients = Substitute.For<IPatientRepository>();
    private readonly IAppointmentRepository _appointments = Substitute.For<IAppointmentRepository>();

    private readonly Guid _patientId = Guid.NewGuid();
    private readonly Guid _otherPatientId = Guid.NewGuid();
    private readonly Doctor _doctor = new()
    {
        Id = Guid.NewGuid(),
        Name = "Dr Chen",
        Specialty = "GP",
        AppointmentDurationMinutes = 30,
        WorkingHours = [new WorkingHours
        {
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(12, 0),
        }],
    };

    private AppointmentService ServiceFor(ICurrentUser currentUser)
    {
        _doctors.GetByIdAsync(_doctor.Id, Arg.Any<CancellationToken>()).Returns(_doctor);
        _patients.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => new Patient { Id = ci.Arg<Guid>(), Name = "P", Email = "p@example.com" });
        _appointments.HasOverlapForDoctorAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _appointments.HasOverlapForPatientAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);
        return new AppointmentService(
            _doctors, _patients, _appointments,
            new AppointmentServiceTests.ImmediateUnitOfWork(),
            new AppointmentServiceTests.FixedClock(Now),
            currentUser);
    }

    private BookAppointmentRequest BookingFor(Guid patientId) => new()
    {
        DoctorId = _doctor.Id,
        PatientId = patientId,
        StartTime = MondaySlot,
    };

    [Fact]
    public async Task Patient_cannot_book_for_another_patient()
    {
        var service = ServiceFor(new FakeCurrentUser { PatientId = _patientId });

        await Assert.ThrowsAsync<ForbiddenException>(() => service.BookAsync(BookingFor(_otherPatientId)));
    }

    [Fact]
    public async Task Patient_can_book_for_themselves()
    {
        var service = ServiceFor(new FakeCurrentUser { PatientId = _patientId });

        var response = await service.BookAsync(BookingFor(_patientId));

        Assert.Equal(_patientId, response.PatientId);
    }

    [Fact]
    public async Task Admin_can_book_for_any_patient()
    {
        var service = ServiceFor(new FakeCurrentUser { IsAdmin = true });

        var response = await service.BookAsync(BookingFor(_otherPatientId));

        Assert.Equal(_otherPatientId, response.PatientId);
    }

    [Fact]
    public async Task Patient_cannot_cancel_another_patients_appointment()
    {
        var appointment = new Appointment
        {
            Id = Guid.NewGuid(),
            PatientId = _otherPatientId,
            StartTime = Now.AddHours(48),
            EndTime = Now.AddHours(48).AddMinutes(30),
            Status = AppointmentStatus.Booked,
        };
        _appointments.GetByIdAsync(appointment.Id, Arg.Any<CancellationToken>()).Returns(appointment);
        var service = ServiceFor(new FakeCurrentUser { PatientId = _patientId });

        await Assert.ThrowsAsync<ForbiddenException>(() => service.CancelAsync(appointment.Id));
    }

    [Fact]
    public async Task Admin_can_cancel_any_appointment()
    {
        var appointment = new Appointment
        {
            Id = Guid.NewGuid(),
            PatientId = _otherPatientId,
            StartTime = Now.AddHours(48),
            EndTime = Now.AddHours(48).AddMinutes(30),
            Status = AppointmentStatus.Booked,
        };
        _appointments.GetByIdAsync(appointment.Id, Arg.Any<CancellationToken>()).Returns(appointment);
        var service = ServiceFor(new FakeCurrentUser { IsAdmin = true });

        var response = await service.CancelAsync(appointment.Id);

        Assert.Equal("Cancelled", response.Status);
    }

    internal sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; init; } = "user-1";
        public Guid? PatientId { get; init; }
        public bool IsAdmin { get; init; }
    }
}
```

- [ ] **Step 3: Run tests to verify they fail**

Run: `dotnet test --filter "FullyQualifiedName~OwnershipTests"`
Expected: compile error — `AppointmentService` has no 6-argument constructor.

- [ ] **Step 4: Add ownership checks to AppointmentService**

Add `ICurrentUser currentUser` as the **last** constructor parameter, then at the top of `BookAsync` (after the doctor and patient lookups, before the past-time rule):

```csharp
        if (!currentUser.IsAdmin && currentUser.PatientId != request.PatientId)
            throw new ForbiddenException("You can only book appointments for yourself.");
```

and in `CancelAsync`, immediately after the appointment is loaded:

```csharp
        if (!currentUser.IsAdmin && currentUser.PatientId != appointment.PatientId)
            throw new ForbiddenException("You can only cancel your own appointments.");
```

Also guard the listings:

```csharp
    public async Task<List<AppointmentResponse>> GetByPatientAsync(Guid patientId, CancellationToken ct = default)
    {
        if (!currentUser.IsAdmin && currentUser.PatientId != patientId)
            throw new ForbiddenException("You can only view your own appointments.");
        return (await appointments.GetByPatientAsync(patientId, ct)).Select(ToResponse).ToList();
    }
```

`GetByDoctorAsync` needs no check — its controller action is already `[Authorize(Roles = "Admin")]`.

- [ ] **Step 5: Add ownership checks to PatientService**

Add `ICurrentUser currentUser` as the last constructor parameter and a guard used by `GetByIdAsync` and `UpdateAsync`:

```csharp
    private void EnsureCanAccess(Guid patientId)
    {
        if (!currentUser.IsAdmin && currentUser.PatientId != patientId)
            throw new ForbiddenException("You can only access your own patient record.");
    }
```

Call `EnsureCanAccess(id);` as the first line of `GetByIdAsync` and `UpdateAsync`. `GetAllAsync`, `CreateAsync` and `DeleteAsync` are admin-only at the controller and need no check.

- [ ] **Step 6: Fix the existing unit tests' constructors**

`AppointmentServiceTests` and `AppointmentCancellationTests` construct `AppointmentService`; add a sixth argument `new OwnershipTests.FakeCurrentUser { IsAdmin = true }` so those tests keep exercising the business rules rather than authorization. `PatientServiceTests` constructs `PatientService`; add `new OwnershipTests.FakeCurrentUser { IsAdmin = true }` as its second argument.

- [ ] **Step 7: Run all tests**

Run: `dotnet test`
Expected: all pass, including the 5 new ownership tests.

- [ ] **Step 8: Commit**

```bash
git add -A
git commit -m "✨ Add ownership authorization to appointment and patient services"
```

---

### Task 5: Auth integration tests + README

**Files:**
- Create: `tests/ClinicBook.Tests/Integration/AuthFlowTests.cs`
- Modify: `README.md`

**Interfaces:**
- Consumes: everything from Tasks 1–4, `ApiFactory` client helpers (Task 3)
- Produces: end-to-end proof of the authorization matrix

- [ ] **Step 1: Write the auth integration tests**

`tests/ClinicBook.Tests/Integration/AuthFlowTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using ClinicBook.Application.Auth;

namespace ClinicBook.Tests.Integration;

public class AuthFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Unauthenticated_request_returns_401()
    {
        var response = await factory.CreateClient().GetAsync("/api/doctors");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_then_login_returns_a_working_token()
    {
        var email = $"login-{Guid.NewGuid():N}@example.com";
        var client = factory.CreateClient();

        var register = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Alex Smith",
            email,
            password = "Password1!pass",
            dateOfBirth = "1990-05-01",
        });
        register.EnsureSuccessStatusCode();

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Password1!pass" });
        login.EnsureSuccessStatusCode();
        var auth = await login.Content.ReadFromJsonAsync<AuthResponse>();

        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.NotNull(auth.PatientId);
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401()
    {
        var email = $"wrongpw-{Guid.NewGuid():N}@example.com";
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Alex Smith",
            email,
            password = "Password1!pass",
            dateOfBirth = "1990-05-01",
        });

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "NotThePassword1!" });

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Patient_calling_admin_endpoint_returns_403()
    {
        var (client, _) = await factory.CreatePatientClientAsync();

        var response = await client.PostAsJsonAsync("/api/doctors", new
        {
            name = "Dr Nope",
            specialty = "GP",
            appointmentDurationMinutes = 30,
            workingHours = Array.Empty<object>(),
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Patient_cannot_book_for_another_patient()
    {
        var admin = await factory.CreateAdminClientAsync();
        var doctor = await CreateDoctorAsync(admin);
        var (client, _) = await factory.CreatePatientClientAsync();
        var (_, otherPatientId) = await factory.CreatePatientClientAsync();

        var response = await client.PostAsJsonAsync("/api/appointments", new
        {
            doctorId = doctor,
            patientId = otherPatientId,
            startTime = NextMonday().ToDateTime(new TimeOnly(9, 0)),
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Patient_can_book_and_cancel_their_own_appointment()
    {
        var admin = await factory.CreateAdminClientAsync();
        var doctor = await CreateDoctorAsync(admin);
        var (client, patientId) = await factory.CreatePatientClientAsync();

        var booking = await client.PostAsJsonAsync("/api/appointments", new
        {
            doctorId = doctor,
            patientId,
            startTime = NextMonday().ToDateTime(new TimeOnly(10, 0)),
        });
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);

        var created = await booking.Content.ReadFromJsonAsync<AppointmentIdOnly>();
        var cancel = await client.PostAsync($"/api/appointments/{created!.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
    }

    [Fact]
    public async Task Registration_links_to_an_existing_unlinked_patient()
    {
        var admin = await factory.CreateAdminClientAsync();
        var email = $"walkin-{Guid.NewGuid():N}@example.com";
        var created = await admin.PostAsJsonAsync("/api/patients", new
        {
            name = "Walk In",
            email,
            dateOfBirth = "1985-03-03",
        });
        created.EnsureSuccessStatusCode();
        var existing = await created.Content.ReadFromJsonAsync<PatientIdOnly>();

        var register = await factory.CreateClient().PostAsJsonAsync("/api/auth/register", new
        {
            name = "Walk In",
            email,
            password = "Password1!pass",
            dateOfBirth = "1985-03-03",
        });
        register.EnsureSuccessStatusCode();
        var auth = await register.Content.ReadFromJsonAsync<AuthResponse>();

        Assert.Equal(existing!.Id, auth!.PatientId);
    }

    private static async Task<Guid> CreateDoctorAsync(HttpClient admin)
    {
        var response = await admin.PostAsJsonAsync("/api/doctors", new
        {
            name = "Dr Chen",
            specialty = "GP",
            appointmentDurationMinutes = 30,
            workingHours = new[] { new { dayOfWeek = "Monday", startTime = "09:00", endTime = "12:00" } },
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DoctorIdOnly>())!.Id;
    }

    private static DateOnly NextMonday()
    {
        var day = DateOnly.FromDateTime(DateTime.Now).AddDays(7);
        while (day.DayOfWeek != DayOfWeek.Monday) day = day.AddDays(1);
        return day;
    }

    private record DoctorIdOnly(Guid Id);
    private record PatientIdOnly(Guid Id);
    private record AppointmentIdOnly(Guid Id);
}
```

- [ ] **Step 2: Run the auth integration tests**

Run: `dotnet test --filter "FullyQualifiedName~AuthFlowTests"`
Expected: 7 passed. Docker must be running.

- [ ] **Step 3: Full suite**

Run: `dotnet test`
Expected: everything passes.

- [ ] **Step 4: Update the README**

Add an Authentication section documenting the two roles, the seeded admin, the required user-secrets commands, and that Swagger has an Authorize button. Note that all endpoints except `/api/auth/*` require a bearer token.

- [ ] **Step 5: Commit, push, open PR**

```bash
git add -A
git commit -m "✨ Add auth integration tests and document authentication"
git push -u origin feature/clinicbook-auth
gh pr create --title "Phase 2: JWT authentication and authorization" --body "<summary of the phase>"
```

---

## Out of scope (per spec)

Refresh tokens, revocation, password reset, email confirmation, MFA, external login providers, Doctor/Receptionist roles, any frontend, rate limiting.
