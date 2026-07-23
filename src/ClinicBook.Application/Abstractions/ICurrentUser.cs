namespace ClinicBook.Application.Abstractions;

/// <summary>The authenticated caller, as seen by Application services.</summary>
public interface ICurrentUser
{
    string? UserId { get; }
    Guid? PatientId { get; }
    bool IsAdmin { get; }
}
