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
            Arg.Is<Doctor>(d => d!.Name == "Dr Chen" && d.WorkingHours.Count == 1),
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
