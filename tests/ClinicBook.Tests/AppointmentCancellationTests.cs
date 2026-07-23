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
            new AppointmentServiceTests.FixedClock(Now),
            // Runs as admin: these tests exercise the cancellation rules, not authorization
            new OwnershipTests.FakeCurrentUser { IsAdmin = true });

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
            Arg.Is<Appointment>(a => a!.Status == AppointmentStatus.Cancelled), Arg.Any<CancellationToken>());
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
