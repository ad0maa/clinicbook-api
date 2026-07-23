using ClinicBook.Domain;

namespace ClinicBook.Application.Abstractions;

public interface IDoctorRepository
{
    Task<Doctor?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<Doctor>> GetAllAsync(CancellationToken ct = default);
    Task AddAsync(Doctor doctor, CancellationToken ct = default);
    Task UpdateAsync(Doctor doctor, CancellationToken ct = default);
    Task DeleteAsync(Doctor doctor, CancellationToken ct = default);
}
