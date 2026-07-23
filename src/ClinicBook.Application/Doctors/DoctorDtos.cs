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
