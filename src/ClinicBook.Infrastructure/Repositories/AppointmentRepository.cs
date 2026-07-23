using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Infrastructure.Repositories;

public class AppointmentRepository(ClinicBookDbContext db) : IAppointmentRepository
{
    public Task<Appointment?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Appointments.FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<List<Appointment>> GetByDoctorAndDateAsync(Guid doctorId, DateOnly date, CancellationToken ct = default)
    {
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);
        return db.Appointments
            .Where(a => a.DoctorId == doctorId && a.StartTime >= dayStart && a.StartTime < dayEnd)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public Task<List<Appointment>> GetByDoctorAsync(Guid doctorId, CancellationToken ct = default) =>
        db.Appointments.Where(a => a.DoctorId == doctorId).OrderBy(a => a.StartTime).AsNoTracking().ToListAsync(ct);

    public Task<List<Appointment>> GetByPatientAsync(Guid patientId, CancellationToken ct = default) =>
        db.Appointments.Where(a => a.PatientId == patientId).OrderBy(a => a.StartTime).AsNoTracking().ToListAsync(ct);

    public async Task AddAsync(Appointment appointment, CancellationToken ct = default)
    {
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(Appointment appointment, CancellationToken ct = default) =>
        db.SaveChangesAsync(ct);

    public Task<bool> HasOverlapForDoctorAsync(Guid doctorId, DateTime start, DateTime end, CancellationToken ct = default) =>
        db.Appointments.AnyAsync(a =>
            a.DoctorId == doctorId
            && a.Status == AppointmentStatus.Booked
            && a.StartTime < end && start < a.EndTime, ct);

    public Task<bool> HasOverlapForPatientAsync(Guid patientId, DateTime start, DateTime end, CancellationToken ct = default) =>
        db.Appointments.AnyAsync(a =>
            a.PatientId == patientId
            && a.Status == AppointmentStatus.Booked
            && a.StartTime < end && start < a.EndTime, ct);
}
