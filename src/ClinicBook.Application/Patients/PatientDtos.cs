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
