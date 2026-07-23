using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Infrastructure.Repositories;

public class DoctorRepository(ClinicBookDbContext db) : IDoctorRepository
{
    public Task<Doctor?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Doctors.Include(d => d.WorkingHours).FirstOrDefaultAsync(d => d.Id == id, ct);

    public Task<List<Doctor>> GetAllAsync(CancellationToken ct = default) =>
        db.Doctors.Include(d => d.WorkingHours).AsNoTracking().ToListAsync(ct);

    public async Task AddAsync(Doctor doctor, CancellationToken ct = default)
    {
        db.Doctors.Add(doctor);
        await db.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(Doctor doctor, CancellationToken ct = default) =>
        db.SaveChangesAsync(ct);

    public async Task DeleteAsync(Doctor doctor, CancellationToken ct = default)
    {
        db.Doctors.Remove(doctor);
        await db.SaveChangesAsync(ct);
    }
}
