namespace ClinicBook.Application.Abstractions;

/// <summary>Injectable time source so business rules are testable. Clinic-local time.</summary>
public interface IClock
{
    DateTime Now { get; }
}
