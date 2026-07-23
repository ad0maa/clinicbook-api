# ClinicBook API Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build ClinicBook, a doctors' clinic appointment-booking REST API, as a learning-first .NET project per the approved spec (`docs/superpowers/specs/2026-07-24-clinic-booking-api-design.md`).

**Architecture:** Five-project clean-architecture solution (Domain / Application / Infrastructure / Api / Tests). Controllers stay thin; business rules live in Application services behind repository interfaces; EF Core + Npgsql implement them in Infrastructure. Slot generation is a pure static function — the unit-testing centrepiece.

**Tech Stack:** .NET 10 (LTS), ASP.NET Core Web API (controllers), EF Core + Npgsql, Postgres (local), Swashbuckle (Swagger UI), xUnit, NSubstitute, Testcontainers.

## Global Constraints

- Target framework `net10.0` — .NET 10 SDK must be installed first (only 8.0.302 present)
- Database: local Postgres, database name `clinicbook` (Homebrew default auth: OS username, no password)
- All appointment times are **clinic-local**, stored as `timestamp without time zone` — no UTC conversion anywhere
- No AutoMapper (manual mapping), no MediatR, no FluentValidation — DataAnnotations only
- Controllers, not minimal APIs
- Errors: RFC 7807 ProblemDetails — `NotFoundException`→404, `ConflictException`→409, `RuleViolationException`→422
- Commit messages use the user's symbols: ✨ feature, 🐛 bugfix, ♻️ refactor, 🪓 removal
- Layer dependency rule: Domain ← Application ← Infrastructure; Api references Application + Infrastructure; nothing references Api

---

### Task 1: .NET 10 SDK + solution scaffold

**Files:**
- Create: `global.json`, `.gitignore`, `ClinicBook.sln`
- Create (via `dotnet new`): `src/ClinicBook.Domain/`, `src/ClinicBook.Application/`, `src/ClinicBook.Infrastructure/`, `src/ClinicBook.Api/`, `tests/ClinicBook.Tests/`

**Interfaces:**
- Consumes: nothing
- Produces: a building 5-project solution with the reference graph from Global Constraints; all later tasks add files into these projects

- [ ] **Step 1: Install the .NET 10 SDK**

```bash
brew install --cask dotnet-sdk
```

Then verify (a new terminal/shell may be needed for PATH refresh):

```bash
dotnet --list-sdks
```

Expected: a `10.0.x` entry alongside `8.0.302`. If brew reports the cask conflicts with an existing install, download the .NET 10 SDK installer pkg from dotnet.microsoft.com instead — both install to `/usr/local/share/dotnet` side-by-side.

- [ ] **Step 2: Pin the SDK with global.json**

Create `global.json`:

```json
{
  "sdk": {
    "version": "10.0.100",
    "rollForward": "latestFeature"
  }
}
```

Run: `dotnet --version` (from the repo root). Expected: `10.0.1xx`.

- [ ] **Step 3: Scaffold solution and projects**

```bash
dotnet new gitignore
dotnet new sln -n ClinicBook
dotnet new classlib -n ClinicBook.Domain -o src/ClinicBook.Domain
dotnet new classlib -n ClinicBook.Application -o src/ClinicBook.Application
dotnet new classlib -n ClinicBook.Infrastructure -o src/ClinicBook.Infrastructure
dotnet new webapi --use-controllers -n ClinicBook.Api -o src/ClinicBook.Api
dotnet new xunit -n ClinicBook.Tests -o tests/ClinicBook.Tests
dotnet sln add src/ClinicBook.Domain src/ClinicBook.Application src/ClinicBook.Infrastructure src/ClinicBook.Api tests/ClinicBook.Tests
```

Delete the template placeholder files: `src/*/Class1.cs`, `tests/ClinicBook.Tests/UnitTest1.cs`, and the Api template's `WeatherForecast.cs` + `Controllers/WeatherForecastController.cs` if generated.

- [ ] **Step 4: Wire project references**

```bash
dotnet add src/ClinicBook.Application reference src/ClinicBook.Domain
dotnet add src/ClinicBook.Infrastructure reference src/ClinicBook.Application src/ClinicBook.Domain
dotnet add src/ClinicBook.Api reference src/ClinicBook.Application src/ClinicBook.Infrastructure
dotnet add tests/ClinicBook.Tests reference src/ClinicBook.Domain src/ClinicBook.Application src/ClinicBook.Infrastructure src/ClinicBook.Api
```

- [ ] **Step 5: Verify build**

Run: `dotnet build`
Expected: `Build succeeded` with 0 errors.

- [ ] **Step 6: Commit**

```bash
git add -A
git commit -m "✨ Scaffold ClinicBook solution: 5-project clean architecture layout"
```

---

### Task 2: Domain entities + DbContext + first migration

**Files:**
- Create: `src/ClinicBook.Domain/Doctor.cs`, `src/ClinicBook.Domain/WorkingHours.cs`, `src/ClinicBook.Domain/Patient.cs`, `src/ClinicBook.Domain/Appointment.cs`
- Create: `src/ClinicBook.Infrastructure/ClinicBookDbContext.cs`
- Modify: `src/ClinicBook.Api/Program.cs`, `src/ClinicBook.Api/appsettings.json`

**Interfaces:**
- Consumes: solution scaffold from Task 1
- Produces: entities `Doctor { Guid Id, string Name, string Specialty, int AppointmentDurationMinutes, List<WorkingHours> WorkingHours }`, `WorkingHours { Guid Id, Guid DoctorId, DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime }`, `Patient { Guid Id, string Name, string Email, DateOnly DateOfBirth }`, `Appointment { Guid Id, Guid DoctorId, Guid PatientId, DateTime StartTime, DateTime EndTime, AppointmentStatus Status, string? Reason, DateTime CreatedAt }`, enum `AppointmentStatus { Booked, Cancelled, Completed }`; `ClinicBookDbContext` with `DbSet<Doctor> Doctors`, `DbSet<Patient> Patients`, `DbSet<Appointment> Appointments`; migrated `clinicbook` database

- [ ] **Step 1: Write the Domain entities**

`src/ClinicBook.Domain/Doctor.cs`:

```csharp
namespace ClinicBook.Domain;

public class Doctor
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Specialty { get; set; }
    public int AppointmentDurationMinutes { get; set; }
    public List<WorkingHours> WorkingHours { get; set; } = [];
}
```

`src/ClinicBook.Domain/WorkingHours.cs`:

```csharp
namespace ClinicBook.Domain;

public class WorkingHours
{
    public Guid Id { get; set; }
    public Guid DoctorId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
}
```

`src/ClinicBook.Domain/Patient.cs`:

```csharp
namespace ClinicBook.Domain;

public class Patient
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public DateOnly DateOfBirth { get; set; }
}
```

`src/ClinicBook.Domain/Appointment.cs`:

```csharp
namespace ClinicBook.Domain;

public enum AppointmentStatus
{
    Booked,
    Cancelled,
    Completed
}

public class Appointment
{
    public Guid Id { get; set; }
    public Guid DoctorId { get; set; }
    public Guid PatientId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public AppointmentStatus Status { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
}
```

- [ ] **Step 2: Add EF Core packages**

```bash
dotnet add src/ClinicBook.Infrastructure package Npgsql.EntityFrameworkCore.PostgreSQL
dotnet add src/ClinicBook.Api package Microsoft.EntityFrameworkCore.Design
dotnet tool install --global dotnet-ef
```

(If `dotnet-ef` is already installed: `dotnet tool update --global dotnet-ef`.)

- [ ] **Step 3: Write the DbContext**

`src/ClinicBook.Infrastructure/ClinicBookDbContext.cs`:

```csharp
using ClinicBook.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Infrastructure;

public class ClinicBookDbContext(DbContextOptions<ClinicBookDbContext> options) : DbContext(options)
{
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Doctor>(b =>
        {
            b.Property(d => d.Name).HasMaxLength(100);
            b.Property(d => d.Specialty).HasMaxLength(100);
            // Cascade: deleting a doctor deletes their working hours
            b.HasMany(d => d.WorkingHours).WithOne().HasForeignKey(w => w.DoctorId);
        });

        modelBuilder.Entity<Patient>(b =>
        {
            b.Property(p => p.Name).HasMaxLength(100);
            b.Property(p => p.Email).HasMaxLength(320);
            b.HasIndex(p => p.Email).IsUnique();
        });

        modelBuilder.Entity<Appointment>(b =>
        {
            // Clinic-local times: no time zone, no UTC conversion
            b.Property(a => a.StartTime).HasColumnType("timestamp without time zone");
            b.Property(a => a.EndTime).HasColumnType("timestamp without time zone");
            b.Property(a => a.CreatedAt).HasColumnType("timestamp without time zone");
            b.Property(a => a.Reason).HasMaxLength(500);
            b.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            b.HasIndex(a => new { a.DoctorId, a.StartTime });
            b.HasOne<Doctor>().WithMany().HasForeignKey(a => a.DoctorId);
            b.HasOne<Patient>().WithMany().HasForeignKey(a => a.PatientId);
        });
    }
}
```

- [ ] **Step 4: Register the DbContext and connection string**

In `src/ClinicBook.Api/appsettings.json` add (keep existing content, add this key):

```json
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=clinicbook;Username=adamtunchay"
  }
}
```

Replace `src/ClinicBook.Api/Program.cs` entirely with:

```csharp
using ClinicBook.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddDbContext<ClinicBookDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

var app = builder.Build();

app.MapControllers();

app.Run();

// Exposes Program to WebApplicationFactory in integration tests
public partial class Program;
```

- [ ] **Step 5: Create the database and first migration**

```bash
createdb clinicbook
```

(If `createdb` is missing, Postgres isn't installed/running: `brew install postgresql@17 && brew services start postgresql@17`. If the DB already exists this errors harmlessly.)

```bash
dotnet ef migrations add InitialCreate -p src/ClinicBook.Infrastructure -s src/ClinicBook.Api
dotnet ef database update -p src/ClinicBook.Infrastructure -s src/ClinicBook.Api
```

Expected: migration files appear under `src/ClinicBook.Infrastructure/Migrations/`, and `database update` finishes with `Done.`

- [ ] **Step 6: Verify schema**

```bash
psql clinicbook -c '\d "Appointments"'
```

Expected: `StartTime`/`EndTime` columns typed `timestamp without time zone`; `Doctors`, `Patients`, `WorkingHours` tables also exist (`\dt` to list).

- [ ] **Step 7: Build and commit**

Run: `dotnet build` — expected: succeeds.

```bash
git add -A
git commit -m "✨ Add domain entities, DbContext and initial migration"
```

---

### Task 3: Doctors CRUD + error-handling pipeline

**Files:**
- Create: `src/ClinicBook.Application/Exceptions.cs`
- Create: `src/ClinicBook.Application/Abstractions/IDoctorRepository.cs`
- Create: `src/ClinicBook.Application/Doctors/DoctorDtos.cs`, `src/ClinicBook.Application/Doctors/DoctorService.cs`
- Create: `src/ClinicBook.Infrastructure/Repositories/DoctorRepository.cs`
- Create: `src/ClinicBook.Api/ApiExceptionHandler.cs`, `src/ClinicBook.Api/Controllers/DoctorsController.cs`
- Modify: `src/ClinicBook.Api/Program.cs`
- Test: `tests/ClinicBook.Tests/DoctorServiceTests.cs`

**Interfaces:**
- Consumes: `Doctor`, `WorkingHours` entities and `ClinicBookDbContext` from Task 2
- Produces: `NotFoundException`, `ConflictException`, `RuleViolationException` (all `: Exception`, ctor takes `string message`); `IDoctorRepository { Task<Doctor?> GetByIdAsync(Guid, CancellationToken), Task<List<Doctor>> GetAllAsync(CancellationToken), Task AddAsync(Doctor, CancellationToken), Task UpdateAsync(Doctor, CancellationToken), Task DeleteAsync(Doctor, CancellationToken) }`; `DoctorService { GetAllAsync, GetByIdAsync(Guid), CreateAsync(CreateDoctorRequest), UpdateAsync(Guid, CreateDoctorRequest), DeleteAsync(Guid) }` returning `DoctorResponse(Guid Id, string Name, string Specialty, int AppointmentDurationMinutes, List<WorkingHoursDto> WorkingHours)`; `WorkingHoursDto(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime)`; Swagger UI at `/swagger`; exception→status mapping used by all later controllers

- [ ] **Step 1: Add test/API packages**

```bash
dotnet add tests/ClinicBook.Tests package NSubstitute
dotnet add src/ClinicBook.Api package Swashbuckle.AspNetCore
```

- [ ] **Step 2: Write application exceptions**

`src/ClinicBook.Application/Exceptions.cs`:

```csharp
namespace ClinicBook.Application;

public class NotFoundException(string message) : Exception(message);
public class ConflictException(string message) : Exception(message);
public class RuleViolationException(string message) : Exception(message);
```

- [ ] **Step 3: Write the repository interface and DTOs**

`src/ClinicBook.Application/Abstractions/IDoctorRepository.cs`:

```csharp
using ClinicBook.Domain;

namespace ClinicBook.Application.Abstractions;

public interface IDoctorRepository
{
    Task<Doctor?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<Doctor>> GetAllAsync(CancellationToken ct = default);
    Task AddAsync(Doctor doctor, CancellationToken ct = default);
    Task UpdateAsync(Doctor doctor, CancellationToken ct = default);
    Task DeleteAsync(Doctor doctor, CancellationToken ct = default);
}
```

`src/ClinicBook.Application/Doctors/DoctorDtos.cs`:

```csharp
using System.ComponentModel.DataAnnotations;

namespace ClinicBook.Application.Doctors;

public record WorkingHoursDto(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);

public record CreateDoctorRequest
{
    [Required, MaxLength(100)]
    public required string Name { get; init; }

    [Required, MaxLength(100)]
    public required string Specialty { get; init; }

    [Range(5, 120)]
    public required int AppointmentDurationMinutes { get; init; }

    public List<WorkingHoursDto> WorkingHours { get; init; } = [];
}

public record DoctorResponse(
    Guid Id,
    string Name,
    string Specialty,
    int AppointmentDurationMinutes,
    List<WorkingHoursDto> WorkingHours);
```

- [ ] **Step 4: Write the failing service tests**

`tests/ClinicBook.Tests/DoctorServiceTests.cs`:

```csharp
using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using ClinicBook.Application.Doctors;
using ClinicBook.Domain;
using NSubstitute;

namespace ClinicBook.Tests;

public class DoctorServiceTests
{
    private readonly IDoctorRepository _repo = Substitute.For<IDoctorRepository>();
    private readonly DoctorService _service;

    public DoctorServiceTests() => _service = new DoctorService(_repo);

    private static CreateDoctorRequest ValidRequest() => new()
    {
        Name = "Dr Chen",
        Specialty = "GP",
        AppointmentDurationMinutes = 15,
        WorkingHours =
        [
            new WorkingHoursDto(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(12, 0)),
        ],
    };

    [Fact]
    public async Task CreateAsync_persists_doctor_and_returns_response()
    {
        var response = await _service.CreateAsync(ValidRequest());

        await _repo.Received(1).AddAsync(
            Arg.Is<Doctor>(d => d.Name == "Dr Chen" && d.WorkingHours.Count == 1),
            Arg.Any<CancellationToken>());
        Assert.Equal("Dr Chen", response.Name);
        Assert.Single(response.WorkingHours);
    }

    [Fact]
    public async Task CreateAsync_rejects_working_hours_block_that_ends_before_it_starts()
    {
        var request = ValidRequest() with
        {
            WorkingHours = [new WorkingHoursDto(DayOfWeek.Monday, new TimeOnly(12, 0), new TimeOnly(9, 0))],
        };

        await Assert.ThrowsAsync<RuleViolationException>(() => _service.CreateAsync(request));
    }

    [Fact]
    public async Task GetByIdAsync_throws_NotFound_for_unknown_id()
    {
        _repo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Doctor?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task UpdateAsync_replaces_working_hours()
    {
        var doctor = new Doctor
        {
            Id = Guid.NewGuid(),
            Name = "Dr Chen",
            Specialty = "GP",
            AppointmentDurationMinutes = 15,
            WorkingHours = [new WorkingHours { DayOfWeek = DayOfWeek.Friday, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0) }],
        };
        _repo.GetByIdAsync(doctor.Id, Arg.Any<CancellationToken>()).Returns(doctor);

        var response = await _service.UpdateAsync(doctor.Id, ValidRequest());

        Assert.Single(response.WorkingHours);
        Assert.Equal(DayOfWeek.Monday, response.WorkingHours[0].DayOfWeek);
    }
}
```

- [ ] **Step 5: Run tests to verify they fail**

Run: `dotnet test --filter "FullyQualifiedName~DoctorServiceTests"`
Expected: compile error — `DoctorService` does not exist. That is the failing state for a not-yet-written class.

- [ ] **Step 6: Implement DoctorService**

`src/ClinicBook.Application/Doctors/DoctorService.cs`:

```csharp
using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;

namespace ClinicBook.Application.Doctors;

public class DoctorService(IDoctorRepository repository)
{
    public async Task<List<DoctorResponse>> GetAllAsync(CancellationToken ct = default) =>
        (await repository.GetAllAsync(ct)).Select(ToResponse).ToList();

    public async Task<DoctorResponse> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        ToResponse(await GetDoctorOrThrowAsync(id, ct));

    public async Task<DoctorResponse> CreateAsync(CreateDoctorRequest request, CancellationToken ct = default)
    {
        ValidateWorkingHours(request.WorkingHours);
        var doctor = new Doctor
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Specialty = request.Specialty,
            AppointmentDurationMinutes = request.AppointmentDurationMinutes,
            WorkingHours = request.WorkingHours.Select(ToEntity).ToList(),
        };
        await repository.AddAsync(doctor, ct);
        return ToResponse(doctor);
    }

    public async Task<DoctorResponse> UpdateAsync(Guid id, CreateDoctorRequest request, CancellationToken ct = default)
    {
        ValidateWorkingHours(request.WorkingHours);
        var doctor = await GetDoctorOrThrowAsync(id, ct);
        doctor.Name = request.Name;
        doctor.Specialty = request.Specialty;
        doctor.AppointmentDurationMinutes = request.AppointmentDurationMinutes;
        doctor.WorkingHours.Clear();
        doctor.WorkingHours.AddRange(request.WorkingHours.Select(ToEntity));
        await repository.UpdateAsync(doctor, ct);
        return ToResponse(doctor);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default) =>
        await repository.DeleteAsync(await GetDoctorOrThrowAsync(id, ct), ct);

    private async Task<Doctor> GetDoctorOrThrowAsync(Guid id, CancellationToken ct) =>
        await repository.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Doctor {id} not found.");

    private static void ValidateWorkingHours(IEnumerable<WorkingHoursDto> workingHours)
    {
        if (workingHours.Any(w => w.EndTime <= w.StartTime))
            throw new RuleViolationException("Working hours must end after they start.");
    }

    private static WorkingHours ToEntity(WorkingHoursDto dto) => new()
    {
        DayOfWeek = dto.DayOfWeek,
        StartTime = dto.StartTime,
        EndTime = dto.EndTime,
    };

    private static DoctorResponse ToResponse(Doctor d) => new(
        d.Id,
        d.Name,
        d.Specialty,
        d.AppointmentDurationMinutes,
        d.WorkingHours
            .OrderBy(w => w.DayOfWeek).ThenBy(w => w.StartTime)
            .Select(w => new WorkingHoursDto(w.DayOfWeek, w.StartTime, w.EndTime))
            .ToList());
}
```

- [ ] **Step 7: Run tests to verify they pass**

Run: `dotnet test --filter "FullyQualifiedName~DoctorServiceTests"`
Expected: 4 passed.

- [ ] **Step 8: Implement the EF repository**

`src/ClinicBook.Infrastructure/Repositories/DoctorRepository.cs`:

```csharp
using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Infrastructure.Repositories;

public class DoctorRepository(ClinicBookDbContext db) : IDoctorRepository
{
    public Task<Doctor?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Doctors.Include(d => d.WorkingHours).FirstOrDefaultAsync(d => d.Id == id, ct);

    public Task<List<Doctor>> GetAllAsync(CancellationToken ct = default) =>
        db.Doctors.Include(d => d.WorkingHours).AsNoTracking().ToListAsync(ct);

    public async Task AddAsync(Doctor doctor, CancellationToken ct = default)
    {
        db.Doctors.Add(doctor);
        await db.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(Doctor doctor, CancellationToken ct = default) =>
        db.SaveChangesAsync(ct);

    public async Task DeleteAsync(Doctor doctor, CancellationToken ct = default)
    {
        db.Doctors.Remove(doctor);
        await db.SaveChangesAsync(ct);
    }
}
```

- [ ] **Step 9: Write the exception handler and controller, wire Program.cs**

`src/ClinicBook.Api/ApiExceptionHandler.cs`:

```csharp
using ClinicBook.Application;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBook.Api;

public class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
            RuleViolationException => (StatusCodes.Status422UnprocessableEntity, "Business rule violated"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred"),
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception");

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = title,
            // Never leak internals on 500s
            Detail = status == StatusCodes.Status500InternalServerError ? null : exception.Message,
        }, ct);
        return true;
    }
}
```

`src/ClinicBook.Api/Controllers/DoctorsController.cs`:

```csharp
using ClinicBook.Application.Doctors;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBook.Api.Controllers;

[ApiController]
[Route("api/doctors")]
public class DoctorsController(DoctorService service) : ControllerBase
{
    [HttpGet]
    public Task<List<DoctorResponse>> GetAll(CancellationToken ct) => service.GetAllAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<DoctorResponse> GetById(Guid id, CancellationToken ct) => service.GetByIdAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<DoctorResponse>> Create(CreateDoctorRequest request, CancellationToken ct)
    {
        var doctor = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = doctor.Id }, doctor);
    }

    [HttpPut("{id:guid}")]
    public Task<DoctorResponse> Update(Guid id, CreateDoctorRequest request, CancellationToken ct) =>
        service.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }
}
```

Replace `src/ClinicBook.Api/Program.cs` with:

```csharp
using ClinicBook.Api;
using ClinicBook.Application.Doctors;
using ClinicBook.Application.Abstractions;
using ClinicBook.Infrastructure;
using ClinicBook.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// String enums in JSON ("Monday", "Booked") instead of bare numbers
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddDbContext<ClinicBookDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddScoped<IDoctorRepository, DoctorRepository>();
builder.Services.AddScoped<DoctorService>();

builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseExceptionHandler();
app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();

app.Run();

// Exposes Program to WebApplicationFactory in integration tests
public partial class Program;
```

- [ ] **Step 10: Smoke-test via Swagger**

Run: `dotnet run --project src/ClinicBook.Api` — open the printed `http://localhost:<port>/swagger`.
POST a doctor (name "Dr Chen", specialty "GP", duration 15, Monday 09:00–12:00 hours), then GET it back; GET a random Guid → expect a 404 ProblemDetails body. Stop the server.

- [ ] **Step 11: Commit**

```bash
git add -A
git commit -m "✨ Add doctors CRUD with service layer, repository and ProblemDetails error handling"
```

---

### Task 4: Patients CRUD

**Files:**
- Create: `src/ClinicBook.Application/Abstractions/IPatientRepository.cs`
- Create: `src/ClinicBook.Application/Patients/PatientDtos.cs`, `src/ClinicBook.Application/Patients/PatientService.cs`
- Create: `src/ClinicBook.Infrastructure/Repositories/PatientRepository.cs`
- Create: `src/ClinicBook.Api/Controllers/PatientsController.cs`
- Modify: `src/ClinicBook.Api/Program.cs` (register `IPatientRepository`/`PatientService`)
- Test: `tests/ClinicBook.Tests/PatientServiceTests.cs`

**Interfaces:**
- Consumes: `Patient` entity (Task 2); exceptions (Task 3)
- Produces: `IPatientRepository { Task<Patient?> GetByIdAsync(Guid, CancellationToken), Task<Patient?> GetByEmailAsync(string, CancellationToken), Task<List<Patient>> GetAllAsync(CancellationToken), Task AddAsync(Patient, CancellationToken), Task UpdateAsync(Patient, CancellationToken), Task DeleteAsync(Patient, CancellationToken) }`; `PatientService { GetAllAsync, GetByIdAsync(Guid), CreateAsync(CreatePatientRequest), UpdateAsync(Guid, CreatePatientRequest), DeleteAsync(Guid) }` returning `PatientResponse(Guid Id, string Name, string Email, DateOnly DateOfBirth)`

- [ ] **Step 1: Write the failing tests**

`tests/ClinicBook.Tests/PatientServiceTests.cs`:

```csharp
using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using ClinicBook.Application.Patients;
using ClinicBook.Domain;
using NSubstitute;

namespace ClinicBook.Tests;

public class PatientServiceTests
{
    private readonly IPatientRepository _repo = Substitute.For<IPatientRepository>();
    private readonly PatientService _service;

    public PatientServiceTests() => _service = new PatientService(_repo);

    private static CreatePatientRequest ValidRequest() => new()
    {
        Name = "Alex Smith",
        Email = "alex@example.com",
        DateOfBirth = new DateOnly(1990, 5, 1),
    };

    [Fact]
    public async Task CreateAsync_persists_patient()
    {
        _repo.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns((Patient?)null);

        var response = await _service.CreateAsync(ValidRequest());

        await _repo.Received(1).AddAsync(Arg.Is<Patient>(p => p.Email == "alex@example.com"), Arg.Any<CancellationToken>());
        Assert.Equal("Alex Smith", response.Name);
    }

    [Fact]
    public async Task CreateAsync_rejects_duplicate_email_with_Conflict()
    {
        _repo.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>())
            .Returns(new Patient { Id = Guid.NewGuid(), Name = "Existing", Email = "alex@example.com" });

        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(ValidRequest()));
    }

    [Fact]
    public async Task GetByIdAsync_throws_NotFound_for_unknown_id()
    {
        _repo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Patient?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetByIdAsync(Guid.NewGuid()));
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test --filter "FullyQualifiedName~PatientServiceTests"`
Expected: compile error — `PatientService` does not exist.

- [ ] **Step 3: Implement interface, DTOs, service**

`src/ClinicBook.Application/Abstractions/IPatientRepository.cs`:

```csharp
using ClinicBook.Domain;

namespace ClinicBook.Application.Abstractions;

public interface IPatientRepository
{
    Task<Patient?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Patient?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<List<Patient>> GetAllAsync(CancellationToken ct = default);
    Task AddAsync(Patient patient, CancellationToken ct = default);
    Task UpdateAsync(Patient patient, CancellationToken ct = default);
    Task DeleteAsync(Patient patient, CancellationToken ct = default);
}
```

`src/ClinicBook.Application/Patients/PatientDtos.cs`:

```csharp
using System.ComponentModel.DataAnnotations;

namespace ClinicBook.Application.Patients;

public record CreatePatientRequest
{
    [Required, MaxLength(100)]
    public required string Name { get; init; }

    [Required, EmailAddress, MaxLength(320)]
    public required string Email { get; init; }

    public required DateOnly DateOfBirth { get; init; }
}

public record PatientResponse(Guid Id, string Name, string Email, DateOnly DateOfBirth);
```

`src/ClinicBook.Application/Patients/PatientService.cs`:

```csharp
using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;

namespace ClinicBook.Application.Patients;

public class PatientService(IPatientRepository repository)
{
    public async Task<List<PatientResponse>> GetAllAsync(CancellationToken ct = default) =>
        (await repository.GetAllAsync(ct)).Select(ToResponse).ToList();

    public async Task<PatientResponse> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        ToResponse(await GetPatientOrThrowAsync(id, ct));

    public async Task<PatientResponse> CreateAsync(CreatePatientRequest request, CancellationToken ct = default)
    {
        await EnsureEmailIsFreeAsync(request.Email, existingId: null, ct);
        var patient = new Patient
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Email = request.Email,
            DateOfBirth = request.DateOfBirth,
        };
        await repository.AddAsync(patient, ct);
        return ToResponse(patient);
    }

    public async Task<PatientResponse> UpdateAsync(Guid id, CreatePatientRequest request, CancellationToken ct = default)
    {
        var patient = await GetPatientOrThrowAsync(id, ct);
        await EnsureEmailIsFreeAsync(request.Email, existingId: id, ct);
        patient.Name = request.Name;
        patient.Email = request.Email;
        patient.DateOfBirth = request.DateOfBirth;
        await repository.UpdateAsync(patient, ct);
        return ToResponse(patient);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default) =>
        await repository.DeleteAsync(await GetPatientOrThrowAsync(id, ct), ct);

    private async Task<Patient> GetPatientOrThrowAsync(Guid id, CancellationToken ct) =>
        await repository.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Patient {id} not found.");

    private async Task EnsureEmailIsFreeAsync(string email, Guid? existingId, CancellationToken ct)
    {
        var existing = await repository.GetByEmailAsync(email, ct);
        if (existing is not null && existing.Id != existingId)
            throw new ConflictException($"A patient with email {email} already exists.");
    }

    private static PatientResponse ToResponse(Patient p) => new(p.Id, p.Name, p.Email, p.DateOfBirth);
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test --filter "FullyQualifiedName~PatientServiceTests"`
Expected: 3 passed.

- [ ] **Step 5: Repository, controller, DI registration**

`src/ClinicBook.Infrastructure/Repositories/PatientRepository.cs`:

```csharp
using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Infrastructure.Repositories;

public class PatientRepository(ClinicBookDbContext db) : IPatientRepository
{
    public Task<Patient?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Patients.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Patient?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        db.Patients.FirstOrDefaultAsync(p => p.Email == email, ct);

    public Task<List<Patient>> GetAllAsync(CancellationToken ct = default) =>
        db.Patients.AsNoTracking().ToListAsync(ct);

    public async Task AddAsync(Patient patient, CancellationToken ct = default)
    {
        db.Patients.Add(patient);
        await db.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(Patient patient, CancellationToken ct = default) =>
        db.SaveChangesAsync(ct);

    public async Task DeleteAsync(Patient patient, CancellationToken ct = default)
    {
        db.Patients.Remove(patient);
        await db.SaveChangesAsync(ct);
    }
}
```

`src/ClinicBook.Api/Controllers/PatientsController.cs`:

```csharp
using ClinicBook.Application.Patients;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBook.Api.Controllers;

[ApiController]
[Route("api/patients")]
public class PatientsController(PatientService service) : ControllerBase
{
    [HttpGet]
    public Task<List<PatientResponse>> GetAll(CancellationToken ct) => service.GetAllAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<PatientResponse> GetById(Guid id, CancellationToken ct) => service.GetByIdAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<PatientResponse>> Create(CreatePatientRequest request, CancellationToken ct)
    {
        var patient = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = patient.Id }, patient);
    }

    [HttpPut("{id:guid}")]
    public Task<PatientResponse> Update(Guid id, CreatePatientRequest request, CancellationToken ct) =>
        service.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }
}
```

In `src/ClinicBook.Api/Program.cs`, below the doctor registrations, add:

```csharp
builder.Services.AddScoped<IPatientRepository, PatientRepository>();
builder.Services.AddScoped<PatientService>();
```

(and add `using ClinicBook.Application.Patients;` to the top).

- [ ] **Step 6: Verify build + full test run**

Run: `dotnet build && dotnet test`
Expected: build succeeds; 7 tests pass.

- [ ] **Step 7: Commit**

```bash
git add -A
git commit -m "✨ Add patients CRUD with unique-email rule"
```

---

### Task 5: Slot generation (the centrepiece)

**Files:**
- Create: `src/ClinicBook.Application/Appointments/SlotCalculator.cs`
- Create: `src/ClinicBook.Application/Abstractions/IAppointmentRepository.cs`
- Create: `src/ClinicBook.Application/Appointments/SlotService.cs`
- Create: `src/ClinicBook.Infrastructure/Repositories/AppointmentRepository.cs`
- Create: `src/ClinicBook.Api/Controllers/SlotsController.cs`
- Modify: `src/ClinicBook.Api/Program.cs`
- Test: `tests/ClinicBook.Tests/SlotCalculatorTests.cs`

**Interfaces:**
- Consumes: `Doctor`, `WorkingHours`, `Appointment`, `AppointmentStatus` (Task 2); `IDoctorRepository` (Task 3); `NotFoundException` (Task 3)
- Produces: `record TimeSlot(DateTime Start, DateTime End)`; `static SlotCalculator.CalculateAvailableSlots(DateOnly date, int durationMinutes, IEnumerable<WorkingHours> workingHours, IEnumerable<Appointment> existingAppointments) : IReadOnlyList<TimeSlot>`; `IAppointmentRepository { Task<Appointment?> GetByIdAsync(Guid, CancellationToken), Task<List<Appointment>> GetByDoctorAndDateAsync(Guid, DateOnly, CancellationToken), Task<List<Appointment>> GetByDoctorAsync(Guid, CancellationToken), Task<List<Appointment>> GetByPatientAsync(Guid, CancellationToken), Task AddAsync(Appointment, CancellationToken), Task UpdateAsync(Appointment, CancellationToken), Task<bool> HasOverlapForDoctorAsync(Guid doctorId, DateTime start, DateTime end, CancellationToken), Task<bool> HasOverlapForPatientAsync(Guid patientId, DateTime start, DateTime end, CancellationToken) }`; `SlotService.GetAvailableSlotsAsync(Guid doctorId, DateOnly date) : Task<IReadOnlyList<TimeSlot>>`; endpoint `GET /api/doctors/{id}/slots?date=YYYY-MM-DD`

- [ ] **Step 1: Write the failing calculator tests**

`tests/ClinicBook.Tests/SlotCalculatorTests.cs`:

```csharp
using ClinicBook.Application.Appointments;
using ClinicBook.Domain;

namespace ClinicBook.Tests;

public class SlotCalculatorTests
{
    // Monday 2026-08-03
    private static readonly DateOnly Monday = new(2026, 8, 3);

    private static WorkingHours Block(DayOfWeek day, int fromHour, int toHour) => new()
    {
        DayOfWeek = day,
        StartTime = new TimeOnly(fromHour, 0),
        EndTime = new TimeOnly(toHour, 0),
    };

    private static Appointment Booked(DateTime start, int minutes) => new()
    {
        StartTime = start,
        EndTime = start.AddMinutes(minutes),
        Status = AppointmentStatus.Booked,
    };

    [Fact]
    public void Generates_contiguous_slots_across_a_working_block()
    {
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30, [Block(DayOfWeek.Monday, 9, 11)], []);

        Assert.Equal(4, slots.Count);
        Assert.Equal(new DateTime(2026, 8, 3, 9, 0, 0), slots[0].Start);
        Assert.Equal(new DateTime(2026, 8, 3, 10, 30, 0), slots[^1].Start);
        Assert.All(slots, s => Assert.Equal(30, (s.End - s.Start).TotalMinutes));
    }

    [Fact]
    public void Returns_empty_when_doctor_does_not_work_that_day()
    {
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30, [Block(DayOfWeek.Tuesday, 9, 17)], []);

        Assert.Empty(slots);
    }

    [Fact]
    public void Excludes_slots_taken_by_booked_appointments()
    {
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30, [Block(DayOfWeek.Monday, 9, 11)],
            [Booked(new DateTime(2026, 8, 3, 9, 30, 0), 30)]);

        Assert.Equal(3, slots.Count);
        Assert.DoesNotContain(slots, s => s.Start == new DateTime(2026, 8, 3, 9, 30, 0));
    }

    [Fact]
    public void Cancelled_appointments_do_not_block_slots()
    {
        var cancelled = Booked(new DateTime(2026, 8, 3, 9, 30, 0), 30);
        cancelled.Status = AppointmentStatus.Cancelled;

        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30, [Block(DayOfWeek.Monday, 9, 11)], [cancelled]);

        Assert.Equal(4, slots.Count);
    }

    [Fact]
    public void Handles_multiple_blocks_in_one_day()
    {
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30,
            [Block(DayOfWeek.Monday, 9, 10), Block(DayOfWeek.Monday, 14, 15)], []);

        Assert.Equal(4, slots.Count);
        Assert.Contains(slots, s => s.Start == new DateTime(2026, 8, 3, 14, 0, 0));
    }

    [Fact]
    public void Drops_partial_slot_that_would_overrun_the_block_end()
    {
        // 09:00-10:00 with 45-minute duration: only one slot fits (09:00), 09:45 would overrun
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 45, [Block(DayOfWeek.Monday, 9, 10)], []);

        Assert.Single(slots);
        Assert.Equal(new DateTime(2026, 8, 3, 9, 0, 0), slots[0].Start);
    }

    [Fact]
    public void Partially_overlapping_appointment_blocks_the_slot()
    {
        // A 30-min appointment at 09:15 overlaps both the 09:00 and 09:30 slots
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30, [Block(DayOfWeek.Monday, 9, 11)],
            [Booked(new DateTime(2026, 8, 3, 9, 15, 0), 30)]);

        Assert.Equal(2, slots.Count);
        Assert.Equal(new DateTime(2026, 8, 3, 10, 0, 0), slots[0].Start);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test --filter "FullyQualifiedName~SlotCalculatorTests"`
Expected: compile error — `SlotCalculator` does not exist.

- [ ] **Step 3: Implement SlotCalculator**

`src/ClinicBook.Application/Appointments/SlotCalculator.cs`:

```csharp
using ClinicBook.Domain;

namespace ClinicBook.Application.Appointments;

public record TimeSlot(DateTime Start, DateTime End);

public static class SlotCalculator
{
    /// <summary>
    /// Computes bookable slots for one day: the doctor's working-hour blocks,
    /// stepped by appointment duration, minus anything overlapping a Booked appointment.
    /// </summary>
    public static IReadOnlyList<TimeSlot> CalculateAvailableSlots(
        DateOnly date,
        int durationMinutes,
        IEnumerable<WorkingHours> workingHours,
        IEnumerable<Appointment> existingAppointments)
    {
        var duration = TimeSpan.FromMinutes(durationMinutes);
        var booked = existingAppointments
            .Where(a => a.Status == AppointmentStatus.Booked)
            .ToList();

        var slots = new List<TimeSlot>();
        foreach (var block in workingHours.Where(w => w.DayOfWeek == date.DayOfWeek))
        {
            var cursor = date.ToDateTime(block.StartTime);
            var blockEnd = date.ToDateTime(block.EndTime);
            while (cursor + duration <= blockEnd)
            {
                var slot = new TimeSlot(cursor, cursor + duration);
                var overlaps = booked.Any(a => a.StartTime < slot.End && slot.Start < a.EndTime);
                if (!overlaps)
                    slots.Add(slot);
                cursor += duration;
            }
        }

        return slots.OrderBy(s => s.Start).ToList();
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test --filter "FullyQualifiedName~SlotCalculatorTests"`
Expected: 7 passed.

- [ ] **Step 5: Appointment repository interface + EF implementation**

`src/ClinicBook.Application/Abstractions/IAppointmentRepository.cs`:

```csharp
using ClinicBook.Domain;

namespace ClinicBook.Application.Abstractions;

public interface IAppointmentRepository
{
    Task<Appointment?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<Appointment>> GetByDoctorAndDateAsync(Guid doctorId, DateOnly date, CancellationToken ct = default);
    Task<List<Appointment>> GetByDoctorAsync(Guid doctorId, CancellationToken ct = default);
    Task<List<Appointment>> GetByPatientAsync(Guid patientId, CancellationToken ct = default);
    Task AddAsync(Appointment appointment, CancellationToken ct = default);
    Task UpdateAsync(Appointment appointment, CancellationToken ct = default);
    Task<bool> HasOverlapForDoctorAsync(Guid doctorId, DateTime start, DateTime end, CancellationToken ct = default);
    Task<bool> HasOverlapForPatientAsync(Guid patientId, DateTime start, DateTime end, CancellationToken ct = default);
}
```

`src/ClinicBook.Infrastructure/Repositories/AppointmentRepository.cs`:

```csharp
using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Infrastructure.Repositories;

public class AppointmentRepository(ClinicBookDbContext db) : IAppointmentRepository
{
    public Task<Appointment?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Appointments.FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<List<Appointment>> GetByDoctorAndDateAsync(Guid doctorId, DateOnly date, CancellationToken ct = default)
    {
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);
        return db.Appointments
            .Where(a => a.DoctorId == doctorId && a.StartTime >= dayStart && a.StartTime < dayEnd)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public Task<List<Appointment>> GetByDoctorAsync(Guid doctorId, CancellationToken ct = default) =>
        db.Appointments.Where(a => a.DoctorId == doctorId).OrderBy(a => a.StartTime).AsNoTracking().ToListAsync(ct);

    public Task<List<Appointment>> GetByPatientAsync(Guid patientId, CancellationToken ct = default) =>
        db.Appointments.Where(a => a.PatientId == patientId).OrderBy(a => a.StartTime).AsNoTracking().ToListAsync(ct);

    public async Task AddAsync(Appointment appointment, CancellationToken ct = default)
    {
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(Appointment appointment, CancellationToken ct = default) =>
        db.SaveChangesAsync(ct);

    public Task<bool> HasOverlapForDoctorAsync(Guid doctorId, DateTime start, DateTime end, CancellationToken ct = default) =>
        db.Appointments.AnyAsync(a =>
            a.DoctorId == doctorId
            && a.Status == AppointmentStatus.Booked
            && a.StartTime < end && start < a.EndTime, ct);

    public Task<bool> HasOverlapForPatientAsync(Guid patientId, DateTime start, DateTime end, CancellationToken ct = default) =>
        db.Appointments.AnyAsync(a =>
            a.PatientId == patientId
            && a.Status == AppointmentStatus.Booked
            && a.StartTime < end && start < a.EndTime, ct);
}
```

- [ ] **Step 6: SlotService + controller + DI**

`src/ClinicBook.Application/Appointments/SlotService.cs`:

```csharp
using ClinicBook.Application.Abstractions;

namespace ClinicBook.Application.Appointments;

public class SlotService(IDoctorRepository doctors, IAppointmentRepository appointments)
{
    public async Task<IReadOnlyList<TimeSlot>> GetAvailableSlotsAsync(Guid doctorId, DateOnly date, CancellationToken ct = default)
    {
        var doctor = await doctors.GetByIdAsync(doctorId, ct)
            ?? throw new NotFoundException($"Doctor {doctorId} not found.");
        var existing = await appointments.GetByDoctorAndDateAsync(doctorId, date, ct);
        return SlotCalculator.CalculateAvailableSlots(
            date, doctor.AppointmentDurationMinutes, doctor.WorkingHours, existing);
    }
}
```

`src/ClinicBook.Api/Controllers/SlotsController.cs`:

```csharp
using ClinicBook.Application.Appointments;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBook.Api.Controllers;

[ApiController]
[Route("api/doctors/{doctorId:guid}/slots")]
public class SlotsController(SlotService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<TimeSlot>> Get(Guid doctorId, [FromQuery] DateOnly date, CancellationToken ct) =>
        service.GetAvailableSlotsAsync(doctorId, date, ct);
}
```

In `src/ClinicBook.Api/Program.cs` add (with `using ClinicBook.Application.Appointments;`):

```csharp
builder.Services.AddScoped<IAppointmentRepository, AppointmentRepository>();
builder.Services.AddScoped<SlotService>();
```

- [ ] **Step 7: Smoke-test slots endpoint**

Run: `dotnet run --project src/ClinicBook.Api`; in Swagger call `GET /api/doctors/{id}/slots?date=<next Monday>` for the Task 3 doctor.
Expected: JSON array of `{start, end}` covering Monday 09:00–12:00 in 15-min steps. Stop the server.

- [ ] **Step 8: Commit**

```bash
git add -A
git commit -m "✨ Add slot generation: calculator, appointment repository and slots endpoint"
```

---

### Task 6: Booking appointments

**Files:**
- Create: `src/ClinicBook.Application/Abstractions/IClock.cs`, `src/ClinicBook.Application/Abstractions/IUnitOfWork.cs`
- Create: `src/ClinicBook.Application/Appointments/AppointmentDtos.cs`, `src/ClinicBook.Application/Appointments/AppointmentService.cs`
- Create: `src/ClinicBook.Infrastructure/SystemClock.cs`, `src/ClinicBook.Infrastructure/EfUnitOfWork.cs`
- Create: `src/ClinicBook.Api/Controllers/AppointmentsController.cs`
- Modify: `src/ClinicBook.Api/Program.cs`
- Test: `tests/ClinicBook.Tests/AppointmentServiceTests.cs`

**Interfaces:**
- Consumes: entities (Task 2); exceptions (Task 3); `IDoctorRepository` (Task 3); `IPatientRepository` (Task 4); `SlotCalculator`, `TimeSlot`, `IAppointmentRepository` (Task 5)
- Produces: `IClock { DateTime Now { get; } }`; `IUnitOfWork { Task ExecuteSerializableAsync(Func<CancellationToken, Task> action, CancellationToken ct = default) }`; `AppointmentService(IDoctorRepository, IPatientRepository, IAppointmentRepository, IUnitOfWork, IClock)` with `BookAsync(BookAppointmentRequest) : Task<AppointmentResponse>`; `BookAppointmentRequest { Guid DoctorId, Guid PatientId, DateTime StartTime, string? Reason }`; `AppointmentResponse(Guid Id, Guid DoctorId, Guid PatientId, DateTime StartTime, DateTime EndTime, string Status, string? Reason)`; Task 7 adds `CancelAsync`/list methods to this same service

- [ ] **Step 1: Write clock + unit-of-work abstractions and DTOs**

`src/ClinicBook.Application/Abstractions/IClock.cs`:

```csharp
namespace ClinicBook.Application.Abstractions;

/// <summary>Injectable time source so business rules are testable. Clinic-local time.</summary>
public interface IClock
{
    DateTime Now { get; }
}
```

`src/ClinicBook.Application/Abstractions/IUnitOfWork.cs`:

```csharp
namespace ClinicBook.Application.Abstractions;

/// <summary>
/// Runs an action inside a Serializable database transaction so
/// check-then-insert booking logic is safe under concurrency.
/// </summary>
public interface IUnitOfWork
{
    Task ExecuteSerializableAsync(Func<CancellationToken, Task> action, CancellationToken ct = default);
}
```

`src/ClinicBook.Application/Appointments/AppointmentDtos.cs`:

```csharp
using System.ComponentModel.DataAnnotations;

namespace ClinicBook.Application.Appointments;

public record BookAppointmentRequest
{
    public required Guid DoctorId { get; init; }
    public required Guid PatientId { get; init; }
    public required DateTime StartTime { get; init; }

    [MaxLength(500)]
    public string? Reason { get; init; }
}

public record AppointmentResponse(
    Guid Id,
    Guid DoctorId,
    Guid PatientId,
    DateTime StartTime,
    DateTime EndTime,
    string Status,
    string? Reason);
```

- [ ] **Step 2: Write the failing booking tests**

`tests/ClinicBook.Tests/AppointmentServiceTests.cs`:

```csharp
using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using ClinicBook.Application.Appointments;
using ClinicBook.Domain;
using NSubstitute;

namespace ClinicBook.Tests;

public class AppointmentServiceTests
{
    // "Now" is Friday 2026-07-31 10:00; bookings target Monday 2026-08-03
    private static readonly DateTime Now = new(2026, 7, 31, 10, 0, 0);
    private static readonly DateTime MondaySlot = new(2026, 8, 3, 9, 0, 0);

    private readonly IDoctorRepository _doctors = Substitute.For<IDoctorRepository>();
    private readonly IPatientRepository _patients = Substitute.For<IPatientRepository>();
    private readonly IAppointmentRepository _appointments = Substitute.For<IAppointmentRepository>();
    private readonly AppointmentService _service;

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

    private readonly Patient _patient = new()
    {
        Id = Guid.NewGuid(),
        Name = "Alex Smith",
        Email = "alex@example.com",
    };

    public AppointmentServiceTests()
    {
        _service = new AppointmentService(
            _doctors, _patients, _appointments, new ImmediateUnitOfWork(), new FixedClock(Now));
        _doctors.GetByIdAsync(_doctor.Id, Arg.Any<CancellationToken>()).Returns(_doctor);
        _patients.GetByIdAsync(_patient.Id, Arg.Any<CancellationToken>()).Returns(_patient);
        _appointments.GetByDoctorAndDateAsync(Arg.Any<Guid>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _appointments.HasOverlapForDoctorAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _appointments.HasOverlapForPatientAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);
    }

    private BookAppointmentRequest Request(DateTime start) => new()
    {
        DoctorId = _doctor.Id,
        PatientId = _patient.Id,
        StartTime = start,
        Reason = "Check-up",
    };

    [Fact]
    public async Task BookAsync_books_a_valid_slot()
    {
        var response = await _service.BookAsync(Request(MondaySlot));

        await _appointments.Received(1).AddAsync(
            Arg.Is<Appointment>(a => a.StartTime == MondaySlot && a.Status == AppointmentStatus.Booked),
            Arg.Any<CancellationToken>());
        Assert.Equal(MondaySlot.AddMinutes(30), response.EndTime);
        Assert.Equal("Booked", response.Status);
    }

    [Fact]
    public async Task BookAsync_rejects_past_start_time()
    {
        await Assert.ThrowsAsync<RuleViolationException>(
            () => _service.BookAsync(Request(Now.AddHours(-1))));
    }

    [Fact]
    public async Task BookAsync_rejects_time_outside_working_hours()
    {
        // Monday 20:00 — outside the 09:00-12:00 block
        await Assert.ThrowsAsync<RuleViolationException>(
            () => _service.BookAsync(Request(new DateTime(2026, 8, 3, 20, 0, 0))));
    }

    [Fact]
    public async Task BookAsync_rejects_time_not_aligned_to_slot_grid()
    {
        // 09:10 is inside working hours but not a grid start (09:00, 09:30, ...)
        await Assert.ThrowsAsync<RuleViolationException>(
            () => _service.BookAsync(Request(new DateTime(2026, 8, 3, 9, 10, 0))));
    }

    [Fact]
    public async Task BookAsync_rejects_slot_already_taken_by_doctor()
    {
        _appointments.HasOverlapForDoctorAsync(_doctor.Id, MondaySlot, MondaySlot.AddMinutes(30), Arg.Any<CancellationToken>())
            .Returns(true);

        await Assert.ThrowsAsync<ConflictException>(() => _service.BookAsync(Request(MondaySlot)));
    }

    [Fact]
    public async Task BookAsync_rejects_patient_with_overlapping_appointment()
    {
        _appointments.HasOverlapForPatientAsync(_patient.Id, MondaySlot, MondaySlot.AddMinutes(30), Arg.Any<CancellationToken>())
            .Returns(true);

        await Assert.ThrowsAsync<ConflictException>(() => _service.BookAsync(Request(MondaySlot)));
    }

    [Fact]
    public async Task BookAsync_throws_NotFound_for_unknown_doctor()
    {
        var request = Request(MondaySlot) with { DoctorId = Guid.NewGuid() };

        await Assert.ThrowsAsync<NotFoundException>(() => _service.BookAsync(request));
    }

    // Test doubles shared with Task 7's tests
    internal sealed class ImmediateUnitOfWork : IUnitOfWork
    {
        public Task ExecuteSerializableAsync(Func<CancellationToken, Task> action, CancellationToken ct = default) =>
            action(ct);
    }

    internal sealed class FixedClock(DateTime now) : IClock
    {
        public DateTime Now => now;
    }
}
```

- [ ] **Step 3: Run tests to verify they fail**

Run: `dotnet test --filter "FullyQualifiedName~AppointmentServiceTests"`
Expected: compile error — `AppointmentService` does not exist.

- [ ] **Step 4: Implement AppointmentService**

`src/ClinicBook.Application/Appointments/AppointmentService.cs`:

```csharp
using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;

namespace ClinicBook.Application.Appointments;

public class AppointmentService(
    IDoctorRepository doctors,
    IPatientRepository patients,
    IAppointmentRepository appointments,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<AppointmentResponse> BookAsync(BookAppointmentRequest request, CancellationToken ct = default)
    {
        var doctor = await doctors.GetByIdAsync(request.DoctorId, ct)
            ?? throw new NotFoundException($"Doctor {request.DoctorId} not found.");
        var patient = await patients.GetByIdAsync(request.PatientId, ct)
            ?? throw new NotFoundException($"Patient {request.PatientId} not found.");

        if (request.StartTime <= clock.Now)
            throw new RuleViolationException("Appointments cannot be booked in the past.");

        var date = DateOnly.FromDateTime(request.StartTime);
        var end = request.StartTime.AddMinutes(doctor.AppointmentDurationMinutes);

        // Rule: must fit working hours and align to the slot grid
        // (grid computed from working hours alone, ignoring existing bookings)
        var gridSlots = SlotCalculator.CalculateAvailableSlots(
            date, doctor.AppointmentDurationMinutes, doctor.WorkingHours, []);
        if (!gridSlots.Any(s => s.Start == request.StartTime))
            throw new RuleViolationException(
                "Requested time is outside the doctor's working hours or not aligned to the appointment grid.");

        var appointment = new Appointment
        {
            Id = Guid.NewGuid(),
            DoctorId = doctor.Id,
            PatientId = patient.Id,
            StartTime = request.StartTime,
            EndTime = end,
            Status = AppointmentStatus.Booked,
            Reason = request.Reason,
            CreatedAt = clock.Now,
        };

        // Overlap checks + insert run atomically under Serializable isolation:
        // two concurrent bookings of the same slot cannot both commit.
        await unitOfWork.ExecuteSerializableAsync(async token =>
        {
            if (await appointments.HasOverlapForDoctorAsync(doctor.Id, request.StartTime, end, token))
                throw new ConflictException("The doctor already has an appointment in that slot.");
            if (await appointments.HasOverlapForPatientAsync(patient.Id, request.StartTime, end, token))
                throw new ConflictException("The patient already has an overlapping appointment.");
            await appointments.AddAsync(appointment, token);
        }, ct);

        return ToResponse(appointment);
    }

    internal static AppointmentResponse ToResponse(Appointment a) => new(
        a.Id, a.DoctorId, a.PatientId, a.StartTime, a.EndTime, a.Status.ToString(), a.Reason);
}
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test --filter "FullyQualifiedName~AppointmentServiceTests"`
Expected: 7 passed.

- [ ] **Step 6: Infrastructure implementations + controller + DI**

`src/ClinicBook.Infrastructure/SystemClock.cs`:

```csharp
using ClinicBook.Application.Abstractions;

namespace ClinicBook.Infrastructure;

public class SystemClock : IClock
{
    public DateTime Now => DateTime.Now; // clinic-local by design (see spec)
}
```

`src/ClinicBook.Infrastructure/EfUnitOfWork.cs`:

```csharp
using System.Data;
using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using Npgsql;

namespace ClinicBook.Infrastructure;

public class EfUnitOfWork(ClinicBookDbContext db) : IUnitOfWork
{
    public async Task ExecuteSerializableAsync(Func<CancellationToken, Task> action, CancellationToken ct = default)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await action(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception ex) when (IsSerializationFailure(ex))
        {
            // Postgres aborted one of two conflicting serializable transactions (SQLSTATE 40001)
            throw new ConflictException("The slot was booked by someone else at the same moment. Please pick another slot.");
        }
    }

    private static bool IsSerializationFailure(Exception ex) =>
        (ex as PostgresException ?? ex.InnerException as PostgresException)?.SqlState == "40001";
}
```

`src/ClinicBook.Api/Controllers/AppointmentsController.cs`:

```csharp
using ClinicBook.Application.Appointments;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBook.Api.Controllers;

[ApiController]
[Route("api/appointments")]
public class AppointmentsController(AppointmentService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<AppointmentResponse>> Book(BookAppointmentRequest request, CancellationToken ct)
    {
        var appointment = await service.BookAsync(request, ct);
        return Created($"/api/appointments/{appointment.Id}", appointment);
    }
}
```

In `src/ClinicBook.Api/Program.cs` add:

```csharp
builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<AppointmentService>();
```

- [ ] **Step 7: Full test run + smoke test**

Run: `dotnet test` — expected: all tests pass (14 + earlier).
Run the API; in Swagger book the Task 3 doctor with the Task 4 patient at a slot returned by the slots endpoint. Expected: 201; re-booking the same slot → 409; a 09:10 start → 422; re-query slots → the booked slot is gone. Stop the server.

- [ ] **Step 8: Commit**

```bash
git add -A
git commit -m "✨ Add appointment booking with slot, overlap and concurrency rules"
```

---

### Task 7: Cancellation + appointment listings

**Files:**
- Modify: `src/ClinicBook.Application/Appointments/AppointmentService.cs`
- Modify: `src/ClinicBook.Api/Controllers/AppointmentsController.cs`, `src/ClinicBook.Api/Controllers/DoctorsController.cs`, `src/ClinicBook.Api/Controllers/PatientsController.cs`
- Test: `tests/ClinicBook.Tests/AppointmentCancellationTests.cs`

**Interfaces:**
- Consumes: `AppointmentService`, `AppointmentResponse`, `ToResponse`, test doubles `ImmediateUnitOfWork`/`FixedClock` (Task 6)
- Produces: `AppointmentService.CancelAsync(Guid id) : Task<AppointmentResponse>`, `AppointmentService.GetByDoctorAsync(Guid) : Task<List<AppointmentResponse>>`, `AppointmentService.GetByPatientAsync(Guid) : Task<List<AppointmentResponse>>`; endpoints `POST /api/appointments/{id}/cancel`, `GET /api/doctors/{id}/appointments`, `GET /api/patients/{id}/appointments`

- [ ] **Step 1: Write the failing cancellation tests**

`tests/ClinicBook.Tests/AppointmentCancellationTests.cs`:

```csharp
using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using ClinicBook.Application.Appointments;
using ClinicBook.Domain;
using NSubstitute;

namespace ClinicBook.Tests;

public class AppointmentCancellationTests
{
    private static readonly DateTime Now = new(2026, 7, 31, 10, 0, 0);

    private readonly IAppointmentRepository _appointments = Substitute.For<IAppointmentRepository>();
    private readonly AppointmentService _service;

    public AppointmentCancellationTests() =>
        _service = new AppointmentService(
            Substitute.For<IDoctorRepository>(),
            Substitute.For<IPatientRepository>(),
            _appointments,
            new AppointmentServiceTests.ImmediateUnitOfWork(),
            new AppointmentServiceTests.FixedClock(Now));

    private Appointment Booked(DateTime start)
    {
        var appointment = new Appointment
        {
            Id = Guid.NewGuid(),
            StartTime = start,
            EndTime = start.AddMinutes(30),
            Status = AppointmentStatus.Booked,
        };
        _appointments.GetByIdAsync(appointment.Id, Arg.Any<CancellationToken>()).Returns(appointment);
        return appointment;
    }

    [Fact]
    public async Task CancelAsync_cancels_when_more_than_24h_before_start()
    {
        var appointment = Booked(Now.AddHours(48));

        var response = await _service.CancelAsync(appointment.Id);

        Assert.Equal("Cancelled", response.Status);
        await _appointments.Received(1).UpdateAsync(
            Arg.Is<Appointment>(a => a.Status == AppointmentStatus.Cancelled), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelAsync_rejects_within_24h_of_start()
    {
        var appointment = Booked(Now.AddHours(23));

        await Assert.ThrowsAsync<RuleViolationException>(() => _service.CancelAsync(appointment.Id));
    }

    [Fact]
    public async Task CancelAsync_rejects_already_cancelled_appointment()
    {
        var appointment = Booked(Now.AddHours(48));
        appointment.Status = AppointmentStatus.Cancelled;

        await Assert.ThrowsAsync<RuleViolationException>(() => _service.CancelAsync(appointment.Id));
    }

    [Fact]
    public async Task CancelAsync_throws_NotFound_for_unknown_id()
    {
        _appointments.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Appointment?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.CancelAsync(Guid.NewGuid()));
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test --filter "FullyQualifiedName~AppointmentCancellationTests"`
Expected: compile error — `CancelAsync` does not exist.

- [ ] **Step 3: Implement cancel + listings in AppointmentService**

Add to `src/ClinicBook.Application/Appointments/AppointmentService.cs` (below `BookAsync`):

```csharp
    public async Task<AppointmentResponse> CancelAsync(Guid id, CancellationToken ct = default)
    {
        var appointment = await appointments.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Appointment {id} not found.");

        if (appointment.Status != AppointmentStatus.Booked)
            throw new RuleViolationException("Only booked appointments can be cancelled.");
        if (appointment.StartTime - clock.Now < TimeSpan.FromHours(24))
            throw new RuleViolationException("Appointments can only be cancelled at least 24 hours before they start.");

        appointment.Status = AppointmentStatus.Cancelled;
        await appointments.UpdateAsync(appointment, ct);
        return ToResponse(appointment);
    }

    public async Task<List<AppointmentResponse>> GetByDoctorAsync(Guid doctorId, CancellationToken ct = default) =>
        (await appointments.GetByDoctorAsync(doctorId, ct)).Select(ToResponse).ToList();

    public async Task<List<AppointmentResponse>> GetByPatientAsync(Guid patientId, CancellationToken ct = default) =>
        (await appointments.GetByPatientAsync(patientId, ct)).Select(ToResponse).ToList();
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test --filter "FullyQualifiedName~AppointmentCancellationTests"`
Expected: 4 passed.

- [ ] **Step 5: Expose the endpoints**

Add to `AppointmentsController`:

```csharp
    [HttpPost("{id:guid}/cancel")]
    public Task<AppointmentResponse> Cancel(Guid id, CancellationToken ct) => service.CancelAsync(id, ct);
```

Add to `DoctorsController` (constructor becomes `DoctorsController(DoctorService service, AppointmentService appointmentService)`; add `using ClinicBook.Application.Appointments;`):

```csharp
    [HttpGet("{id:guid}/appointments")]
    public Task<List<AppointmentResponse>> GetAppointments(Guid id, CancellationToken ct) =>
        appointmentService.GetByDoctorAsync(id, ct);
```

Add to `PatientsController` (constructor becomes `PatientsController(PatientService service, AppointmentService appointmentService)`; add `using ClinicBook.Application.Appointments;`):

```csharp
    [HttpGet("{id:guid}/appointments")]
    public Task<List<AppointmentResponse>> GetAppointments(Guid id, CancellationToken ct) =>
        appointmentService.GetByPatientAsync(id, ct);
```

- [ ] **Step 6: Full test run + commit**

Run: `dotnet test` — expected: all pass (18 + earlier).

```bash
git add -A
git commit -m "✨ Add appointment cancellation with 24h rule and appointment listings"
```

---

### Task 8: Integration tests (Testcontainers) + README

**Files:**
- Create: `tests/ClinicBook.Tests/Integration/ApiFactory.cs`, `tests/ClinicBook.Tests/Integration/BookingFlowTests.cs`
- Create: `README.md`

**Interfaces:**
- Consumes: the whole API surface (Tasks 3–7); `public partial class Program` (Task 2)
- Produces: end-to-end proof the wiring works against real Postgres, including the concurrency path a unit test cannot exercise

- [ ] **Step 1: Add packages**

```bash
dotnet add tests/ClinicBook.Tests package Microsoft.AspNetCore.Mvc.Testing
dotnet add tests/ClinicBook.Tests package Testcontainers.PostgreSql
```

Docker Desktop (or Colima) must be running for these tests: `docker info` should succeed. If Docker is unavailable, skip this task's test runs and note it — the fallback is pointing `ApiFactory` at a local `clinicbook_test` database.

- [ ] **Step 2: Write the test factory**

`tests/ClinicBook.Tests/Integration/ApiFactory.cs`:

```csharp
using ClinicBook.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace ClinicBook.Tests.Integration;

public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine")
        .Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Default", _postgres.GetConnectionString());

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ClinicBookDbContext>().Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
```

- [ ] **Step 3: Write the booking-flow tests**

`tests/ClinicBook.Tests/Integration/BookingFlowTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using ClinicBook.Application.Appointments;
using ClinicBook.Application.Doctors;
using ClinicBook.Application.Patients;

namespace ClinicBook.Tests.Integration;

public class BookingFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    // Next Monday from "today", far enough out that the 24h/past rules never interfere
    private static readonly DateOnly BookingDate = NextMonday();
    private static readonly DateTime SlotStart = BookingDate.ToDateTime(new TimeOnly(9, 0));

    private static DateOnly NextMonday()
    {
        var day = DateOnly.FromDateTime(DateTime.Now).AddDays(7);
        while (day.DayOfWeek != DayOfWeek.Monday) day = day.AddDays(1);
        return day;
    }

    private async Task<DoctorResponse> CreateDoctorAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/doctors", new
        {
            name = "Dr Chen",
            specialty = "GP",
            appointmentDurationMinutes = 30,
            workingHours = new[] { new { dayOfWeek = "Monday", startTime = "09:00", endTime = "12:00" } },
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DoctorResponse>())!;
    }

    private async Task<PatientResponse> CreatePatientAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/patients", new
        {
            name = "Alex Smith",
            email,
            dateOfBirth = "1990-05-01",
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PatientResponse>())!;
    }

    [Fact]
    public async Task Full_booking_flow_works_end_to_end()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreatePatientAsync($"flow-{Guid.NewGuid():N}@example.com");

        // Slots exist before booking
        var slots = await _client.GetFromJsonAsync<List<TimeSlot>>(
            $"/api/doctors/{doctor.Id}/slots?date={BookingDate:yyyy-MM-dd}");
        Assert.NotNull(slots);
        Assert.Contains(slots, s => s.Start == SlotStart);

        // Book the 09:00 slot
        var booking = await _client.PostAsJsonAsync("/api/appointments", new
        {
            doctorId = doctor.Id,
            patientId = patient.Id,
            startTime = SlotStart,
            reason = "Check-up",
        });
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);

        // The slot is no longer offered
        var slotsAfter = await _client.GetFromJsonAsync<List<TimeSlot>>(
            $"/api/doctors/{doctor.Id}/slots?date={BookingDate:yyyy-MM-dd}");
        Assert.DoesNotContain(slotsAfter!, s => s.Start == SlotStart);
    }

    [Fact]
    public async Task Double_booking_same_slot_returns_409()
    {
        var doctor = await CreateDoctorAsync();
        var patient1 = await CreatePatientAsync($"dbl1-{Guid.NewGuid():N}@example.com");
        var patient2 = await CreatePatientAsync($"dbl2-{Guid.NewGuid():N}@example.com");
        var slotStart = BookingDate.ToDateTime(new TimeOnly(10, 0));

        var first = await _client.PostAsJsonAsync("/api/appointments",
            new { doctorId = doctor.Id, patientId = patient1.Id, startTime = slotStart });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _client.PostAsJsonAsync("/api/appointments",
            new { doctorId = doctor.Id, patientId = patient2.Id, startTime = slotStart });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Concurrent_bookings_of_same_slot_only_one_succeeds()
    {
        var doctor = await CreateDoctorAsync();
        var patient1 = await CreatePatientAsync($"race1-{Guid.NewGuid():N}@example.com");
        var patient2 = await CreatePatientAsync($"race2-{Guid.NewGuid():N}@example.com");
        var slotStart = BookingDate.ToDateTime(new TimeOnly(11, 0));

        var attempts = await Task.WhenAll(
            _client.PostAsJsonAsync("/api/appointments",
                new { doctorId = doctor.Id, patientId = patient1.Id, startTime = slotStart }),
            _client.PostAsJsonAsync("/api/appointments",
                new { doctorId = doctor.Id, patientId = patient2.Id, startTime = slotStart }));

        Assert.Single(attempts, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(attempts, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Booking_off_grid_time_returns_422()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreatePatientAsync($"grid-{Guid.NewGuid():N}@example.com");

        var response = await _client.PostAsJsonAsync("/api/appointments", new
        {
            doctorId = doctor.Id,
            patientId = patient.Id,
            startTime = BookingDate.ToDateTime(new TimeOnly(9, 10)),
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Duplicate_patient_email_returns_409()
    {
        var email = $"dupe-{Guid.NewGuid():N}@example.com";
        await CreatePatientAsync(email);

        var response = await _client.PostAsJsonAsync("/api/patients",
            new { name = "Someone Else", email, dateOfBirth = "1985-01-01" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
```

- [ ] **Step 4: Run the integration tests**

Run: `dotnet test --filter "FullyQualifiedName~BookingFlowTests"`
Expected: 5 passed (first run pulls the `postgres:17-alpine` image, so allow a minute).

Note on the concurrency test: both requests may serialize through the connection pool and hit the ordinary overlap check (409 via `HasOverlapForDoctorAsync`), or genuinely race and hit the Serializable-abort path (409 via SQLSTATE 40001 → `ConflictException`). Either way exactly one 201 and one 409 is the required outcome — the test asserts the contract, not the code path.

- [ ] **Step 5: Full suite + README**

Run: `dotnet test` — expected: everything passes.

Create `README.md`:

```markdown
# ClinicBook

A doctors' clinic appointment-booking REST API — a .NET 10 learning project.

## Stack

ASP.NET Core Web API (controllers) · EF Core + Npgsql · Postgres · xUnit + NSubstitute + Testcontainers · Swagger

## Architecture

Clean-architecture layering: `Domain` (entities) ← `Application` (services, business rules, repository interfaces) ← `Infrastructure` (EF Core implementations) ← `Api` (controllers, DI, middleware).

## Running

```bash
createdb clinicbook
dotnet ef database update -p src/ClinicBook.Infrastructure -s src/ClinicBook.Api
dotnet run --project src/ClinicBook.Api
```

Swagger UI: `http://localhost:<port>/swagger`

## Tests

```bash
dotnet test        # unit + integration (integration needs Docker running)
```

## Design docs

- Spec: `docs/superpowers/specs/2026-07-24-clinic-booking-api-design.md`
- Plan: `docs/superpowers/plans/2026-07-24-clinicbook-api.md`
```

- [ ] **Step 6: Commit**

```bash
git add -A
git commit -m "✨ Add Testcontainers integration tests and README"
```

---

## Out of scope (per spec)

- JWT auth (phase 2 — separate spec/plan)
- Any client/frontend, real medical data, notifications, payments, recurring appointments, multi-clinic support
