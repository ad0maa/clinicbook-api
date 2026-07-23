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
        // Runs as admin: these tests exercise business rules, not authorization (see OwnershipTests)
        _service = new AppointmentService(
            _doctors, _patients, _appointments, new ImmediateUnitOfWork(), new FixedClock(Now),
            new OwnershipTests.FakeCurrentUser { IsAdmin = true });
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
            Arg.Is<Appointment>(a => a!.StartTime == MondaySlot && a.Status == AppointmentStatus.Booked),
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

    // Test doubles shared with the cancellation tests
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
