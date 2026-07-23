using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Infrastructure.Repositories;

public class PatientRepository(ClinicBookDbContext db) : IPatientRepository
{
    public Task<Patient?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Patients.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Patient?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        db.Patients.FirstOrDefaultAsync(p => p.Email == email, ct);

    public Task<List<Patient>> GetAllAsync(CancellationToken ct = default) =>
        db.Patients.AsNoTracking().ToListAsync(ct);

    public async Task AddAsync(Patient patient, CancellationToken ct = default)
    {
        db.Patients.Add(patient);
        await db.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(Patient patient, CancellationToken ct = default) =>
        db.SaveChangesAsync(ct);

    public async Task DeleteAsync(Patient patient, CancellationToken ct = default)
    {
        db.Patients.Remove(patient);
        await db.SaveChangesAsync(ct);
    }
}
