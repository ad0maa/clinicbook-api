namespace ClinicBook.Domain;

public class Patient
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public DateOnly DateOfBirth { get; set; }

    /// <summary>Identity user id once this patient registers a login. Null for admin-entered walk-ins.</summary>
    public string? UserId { get; set; }
}
