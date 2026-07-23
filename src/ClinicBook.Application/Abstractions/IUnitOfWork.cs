namespace ClinicBook.Application.Abstractions;

/// <summary>
/// Runs an action inside a Serializable database transaction so
/// check-then-insert booking logic is safe under concurrency.
/// </summary>
public interface IUnitOfWork
{
    Task ExecuteSerializableAsync(Func<CancellationToken, Task> action, CancellationToken ct = default);
}
