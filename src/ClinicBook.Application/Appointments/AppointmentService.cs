using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;

namespace ClinicBook.Application.Appointments;

public class AppointmentService(
    IDoctorRepository doctors,
    IPatientRepository patients,
    IAppointmentRepository appointments,
    IUnitOfWork unitOfWork,
    IClock clock,
    ICurrentUser currentUser)
{
    public async Task<AppointmentResponse> BookAsync(BookAppointmentRequest request, CancellationToken ct = default)
    {
        var doctor = await doctors.GetByIdAsync(request.DoctorId, ct)
            ?? throw new NotFoundException($"Doctor {request.DoctorId} not found.");
        var patient = await patients.GetByIdAsync(request.PatientId, ct)
            ?? throw new NotFoundException($"Patient {request.PatientId} not found.");

        if (!currentUser.IsAdmin && currentUser.PatientId != request.PatientId)
            throw new ForbiddenException("You can only book appointments for yourself.");

        if (request.StartTime <= clock.Now)
            throw new RuleViolationException("Appointments cannot be booked in the past.");

        var date = DateOnly.FromDateTime(request.StartTime);
        var end = request.StartTime.AddMinutes(doctor.AppointmentDurationMinutes);

        // Rule: must fit working hours and align to the slot grid
        // (grid computed from working hours alone, ignoring existing bookings)
        var gridSlots = SlotCalculator.CalculateAvailableSlots(
            date, doctor.AppointmentDurationMinutes, doctor.WorkingHours, []);
        if (!gridSlots.Any(s => s.Start == request.StartTime))
            throw new RuleViolationException(
                "Requested time is outside the doctor's working hours or not aligned to the appointment grid.");

        var appointment = new Appointment
        {
            Id = Guid.NewGuid(),
            DoctorId = doctor.Id,
            PatientId = patient.Id,
            StartTime = request.StartTime,
            EndTime = end,
            Status = AppointmentStatus.Booked,
            Reason = request.Reason,
            CreatedAt = clock.Now,
        };

        // Overlap checks + insert run atomically under Serializable isolation:
        // two concurrent bookings of the same slot cannot both commit.
        await unitOfWork.ExecuteSerializableAsync(async token =>
        {
            if (await appointments.HasOverlapForDoctorAsync(doctor.Id, request.StartTime, end, token))
                throw new ConflictException("The doctor already has an appointment in that slot.");
            if (await appointments.HasOverlapForPatientAsync(patient.Id, request.StartTime, end, token))
                throw new ConflictException("The patient already has an overlapping appointment.");
            await appointments.AddAsync(appointment, token);
        }, ct);

        return ToResponse(appointment);
    }

    public async Task<AppointmentResponse> CancelAsync(Guid id, CancellationToken ct = default)
    {
        var appointment = await appointments.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Appointment {id} not found.");

        if (!currentUser.IsAdmin && currentUser.PatientId != appointment.PatientId)
            throw new ForbiddenException("You can only cancel your own appointments.");

        if (appointment.Status != AppointmentStatus.Booked)
            throw new RuleViolationException("Only booked appointments can be cancelled.");
        if (appointment.StartTime - clock.Now < TimeSpan.FromHours(24))
            throw new RuleViolationException("Appointments can only be cancelled at least 24 hours before they start.");

        appointment.Status = AppointmentStatus.Cancelled;
        await appointments.UpdateAsync(appointment, ct);
        return ToResponse(appointment);
    }

    public async Task<List<AppointmentResponse>> GetByDoctorAsync(Guid doctorId, CancellationToken ct = default) =>
        (await appointments.GetByDoctorAsync(doctorId, ct)).Select(ToResponse).ToList();

    public async Task<List<AppointmentResponse>> GetByPatientAsync(Guid patientId, CancellationToken ct = default)
    {
        if (!currentUser.IsAdmin && currentUser.PatientId != patientId)
            throw new ForbiddenException("You can only view your own appointments.");
        return (await appointments.GetByPatientAsync(patientId, ct)).Select(ToResponse).ToList();
    }

    internal static AppointmentResponse ToResponse(Appointment a) => new(
        a.Id, a.DoctorId, a.PatientId, a.StartTime, a.EndTime, a.Status.ToString(), a.Reason);
}
