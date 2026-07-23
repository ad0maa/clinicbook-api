using ClinicBook.Domain;

namespace ClinicBook.Application.Abstractions;

public interface IAppointmentRepository
{
    Task<Appointment?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<Appointment>> GetByDoctorAndDateAsync(Guid doctorId, DateOnly date, CancellationToken ct = default);
    Task<List<Appointment>> GetByDoctorAsync(Guid doctorId, CancellationToken ct = default);
    Task<List<Appointment>> GetByPatientAsync(Guid patientId, CancellationToken ct = default);
    Task AddAsync(Appointment appointment, CancellationToken ct = default);
    Task UpdateAsync(Appointment appointment, CancellationToken ct = default);
    Task<bool> HasOverlapForDoctorAsync(Guid doctorId, DateTime start, DateTime end, CancellationToken ct = default);
    Task<bool> HasOverlapForPatientAsync(Guid patientId, DateTime start, DateTime end, CancellationToken ct = default);
}
