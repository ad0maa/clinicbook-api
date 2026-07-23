using ClinicBook.Application.Abstractions;

namespace ClinicBook.Application.Appointments;

public class SlotService(IDoctorRepository doctors, IAppointmentRepository appointments)
{
    public async Task<IReadOnlyList<TimeSlot>> GetAvailableSlotsAsync(Guid doctorId, DateOnly date, CancellationToken ct = default)
    {
        var doctor = await doctors.GetByIdAsync(doctorId, ct)
            ?? throw new NotFoundException($"Doctor {doctorId} not found.");
        var existing = await appointments.GetByDoctorAndDateAsync(doctorId, date, ct);
        return SlotCalculator.CalculateAvailableSlots(
            date, doctor.AppointmentDurationMinutes, doctor.WorkingHours, existing);
    }
}
