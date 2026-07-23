using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;

namespace ClinicBook.Application.Doctors;

public class DoctorService(IDoctorRepository repository)
{
    public async Task<List<DoctorResponse>> GetAllAsync(CancellationToken ct = default) =>
        (await repository.GetAllAsync(ct)).Select(ToResponse).ToList();

    public async Task<DoctorResponse> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        ToResponse(await GetDoctorOrThrowAsync(id, ct));

    public async Task<DoctorResponse> CreateAsync(CreateDoctorRequest request, CancellationToken ct = default)
    {
        ValidateWorkingHours(request.WorkingHours);
        var doctor = new Doctor
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Specialty = request.Specialty,
            AppointmentDurationMinutes = request.AppointmentDurationMinutes,
            WorkingHours = request.WorkingHours.Select(ToEntity).ToList(),
        };
        await repository.AddAsync(doctor, ct);
        return ToResponse(doctor);
    }

    public async Task<DoctorResponse> UpdateAsync(Guid id, CreateDoctorRequest request, CancellationToken ct = default)
    {
        ValidateWorkingHours(request.WorkingHours);
        var doctor = await GetDoctorOrThrowAsync(id, ct);
        doctor.Name = request.Name;
        doctor.Specialty = request.Specialty;
        doctor.AppointmentDurationMinutes = request.AppointmentDurationMinutes;
        doctor.WorkingHours.Clear();
        doctor.WorkingHours.AddRange(request.WorkingHours.Select(ToEntity));
        await repository.UpdateAsync(doctor, ct);
        return ToResponse(doctor);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default) =>
        await repository.DeleteAsync(await GetDoctorOrThrowAsync(id, ct), ct);

    private async Task<Doctor> GetDoctorOrThrowAsync(Guid id, CancellationToken ct) =>
        await repository.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Doctor {id} not found.");

    private static void ValidateWorkingHours(IEnumerable<WorkingHoursDto> workingHours)
    {
        if (workingHours.Any(w => w.EndTime <= w.StartTime))
            throw new RuleViolationException("Working hours must end after they start.");
    }

    private static WorkingHours ToEntity(WorkingHoursDto dto) => new()
    {
        DayOfWeek = dto.DayOfWeek,
        StartTime = dto.StartTime,
        EndTime = dto.EndTime,
    };

    private static DoctorResponse ToResponse(Doctor d) => new(
        d.Id,
        d.Name,
        d.Specialty,
        d.AppointmentDurationMinutes,
        d.WorkingHours
            .OrderBy(w => w.DayOfWeek).ThenBy(w => w.StartTime)
            .Select(w => new WorkingHoursDto(w.DayOfWeek, w.StartTime, w.EndTime))
            .ToList());
}
