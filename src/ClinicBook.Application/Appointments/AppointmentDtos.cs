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
