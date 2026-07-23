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
