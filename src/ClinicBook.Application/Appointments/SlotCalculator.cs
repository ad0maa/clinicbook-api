using ClinicBook.Domain;

namespace ClinicBook.Application.Appointments;

public record TimeSlot(DateTime Start, DateTime End);

public static class SlotCalculator
{
    /// <summary>
    /// Computes bookable slots for one day: the doctor's working-hour blocks,
    /// stepped by appointment duration, minus anything overlapping a Booked appointment.
    /// </summary>
    public static IReadOnlyList<TimeSlot> CalculateAvailableSlots(
        DateOnly date,
        int durationMinutes,
        IEnumerable<WorkingHours> workingHours,
        IEnumerable<Appointment> existingAppointments)
    {
        var duration = TimeSpan.FromMinutes(durationMinutes);
        var booked = existingAppointments
            .Where(a => a.Status == AppointmentStatus.Booked)
            .ToList();

        var slots = new List<TimeSlot>();
        foreach (var block in workingHours.Where(w => w.DayOfWeek == date.DayOfWeek))
        {
            var cursor = date.ToDateTime(block.StartTime);
            var blockEnd = date.ToDateTime(block.EndTime);
            while (cursor + duration <= blockEnd)
            {
                var slot = new TimeSlot(cursor, cursor + duration);
                var overlaps = booked.Any(a => a.StartTime < slot.End && slot.Start < a.EndTime);
                if (!overlaps)
                    slots.Add(slot);
                cursor += duration;
            }
        }

        return slots.OrderBy(s => s.Start).ToList();
    }
}
