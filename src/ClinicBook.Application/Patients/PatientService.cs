using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;

namespace ClinicBook.Application.Patients;

public class PatientService(IPatientRepository repository, ICurrentUser currentUser)
{
    public async Task<List<PatientResponse>> GetAllAsync(CancellationToken ct = default) =>
        (await repository.GetAllAsync(ct)).Select(ToResponse).ToList();

    public async Task<PatientResponse> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        EnsureCanAccess(id);
        return ToResponse(await GetPatientOrThrowAsync(id, ct));
    }

    public async Task<PatientResponse> CreateAsync(CreatePatientRequest request, CancellationToken ct = default)
    {
        await EnsureEmailIsFreeAsync(request.Email, existingId: null, ct);
        var patient = new Patient
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Email = request.Email,
            DateOfBirth = request.DateOfBirth,
        };
        await repository.AddAsync(patient, ct);
        return ToResponse(patient);
    }

    public async Task<PatientResponse> UpdateAsync(Guid id, CreatePatientRequest request, CancellationToken ct = default)
    {
        EnsureCanAccess(id);
        var patient = await GetPatientOrThrowAsync(id, ct);
        await EnsureEmailIsFreeAsync(request.Email, existingId: id, ct);
        patient.Name = request.Name;
        patient.Email = request.Email;
        patient.DateOfBirth = request.DateOfBirth;
        await repository.UpdateAsync(patient, ct);
        return ToResponse(patient);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default) =>
        await repository.DeleteAsync(await GetPatientOrThrowAsync(id, ct), ct);

    private void EnsureCanAccess(Guid patientId)
    {
        if (!currentUser.IsAdmin && currentUser.PatientId != patientId)
            throw new ForbiddenException("You can only access your own patient record.");
    }

    private async Task<Patient> GetPatientOrThrowAsync(Guid id, CancellationToken ct) =>
        await repository.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Patient {id} not found.");

    private async Task EnsureEmailIsFreeAsync(string email, Guid? existingId, CancellationToken ct)
    {
        var existing = await repository.GetByEmailAsync(email, ct);
        if (existing is not null && existing.Id != existingId)
            throw new ConflictException($"A patient with email {email} already exists.");
    }

    private static PatientResponse ToResponse(Patient p) => new(p.Id, p.Name, p.Email, p.DateOfBirth);
}
