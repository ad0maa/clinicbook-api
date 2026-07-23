using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;

namespace ClinicBook.Application.Appointments;

public class AppointmentService(
    IDoctorRepository doctors,
    IPatientRepository patients,
    IAppointmentRepository appointments,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<AppointmentResponse> BookAsync(BookAppointmentRequest request, CancellationToken ct = default)
    {
        var doctor = await doctors.GetByIdAsync(request.DoctorId, ct)
            ?? throw new NotFoundException($"Doctor {request.DoctorId} not found.");
        var patient = await patients.GetByIdAsync(request.PatientId, ct)
            ?? throw new NotFoundException($"Patient {request.PatientId} not found.");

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

    internal static AppointmentResponse ToResponse(Appointment a) => new(
        a.Id, a.DoctorId, a.PatientId, a.StartTime, a.EndTime, a.Status.ToString(), a.Reason);
}
