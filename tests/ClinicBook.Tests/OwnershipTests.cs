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

    private Appointment BookedAppointmentFor(Guid patientId)
    {
        var appointment = new Appointment
        {
            Id = Guid.NewGuid(),
            PatientId = patientId,
            StartTime = Now.AddHours(48),
            EndTime = Now.AddHours(48).AddMinutes(30),
            Status = AppointmentStatus.Booked,
        };
        _appointments.GetByIdAsync(appointment.Id, Arg.Any<CancellationToken>()).Returns(appointment);
        return appointment;
    }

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
        var appointment = BookedAppointmentFor(_otherPatientId);
        var service = ServiceFor(new FakeCurrentUser { PatientId = _patientId });

        await Assert.ThrowsAsync<ForbiddenException>(() => service.CancelAsync(appointment.Id));
    }

    [Fact]
    public async Task Admin_can_cancel_any_appointment()
    {
        var appointment = BookedAppointmentFor(_otherPatientId);
        var service = ServiceFor(new FakeCurrentUser { IsAdmin = true });

        var response = await service.CancelAsync(appointment.Id);

        Assert.Equal("Cancelled", response.Status);
    }

    [Fact]
    public async Task Patient_cannot_list_another_patients_appointments()
    {
        var service = ServiceFor(new FakeCurrentUser { PatientId = _patientId });

        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetByPatientAsync(_otherPatientId));
    }

    internal sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; init; } = "user-1";
        public Guid? PatientId { get; init; }
        public bool IsAdmin { get; init; }
    }
}
