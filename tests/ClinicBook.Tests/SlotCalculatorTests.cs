using ClinicBook.Application.Appointments;
using ClinicBook.Domain;

namespace ClinicBook.Tests;

public class SlotCalculatorTests
{
    // Monday 2026-08-03
    private static readonly DateOnly Monday = new(2026, 8, 3);

    private static WorkingHours Block(DayOfWeek day, int fromHour, int toHour) => new()
    {
        DayOfWeek = day,
        StartTime = new TimeOnly(fromHour, 0),
        EndTime = new TimeOnly(toHour, 0),
    };

    private static Appointment Booked(DateTime start, int minutes) => new()
    {
        StartTime = start,
        EndTime = start.AddMinutes(minutes),
        Status = AppointmentStatus.Booked,
    };

    [Fact]
    public void Generates_contiguous_slots_across_a_working_block()
    {
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30, [Block(DayOfWeek.Monday, 9, 11)], []);

        Assert.Equal(4, slots.Count);
        Assert.Equal(new DateTime(2026, 8, 3, 9, 0, 0), slots[0].Start);
        Assert.Equal(new DateTime(2026, 8, 3, 10, 30, 0), slots[^1].Start);
        Assert.All(slots, s => Assert.Equal(30, (s.End - s.Start).TotalMinutes));
    }

    [Fact]
    public void Returns_empty_when_doctor_does_not_work_that_day()
    {
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30, [Block(DayOfWeek.Tuesday, 9, 17)], []);

        Assert.Empty(slots);
    }

    [Fact]
    public void Excludes_slots_taken_by_booked_appointments()
    {
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30, [Block(DayOfWeek.Monday, 9, 11)],
            [Booked(new DateTime(2026, 8, 3, 9, 30, 0), 30)]);

        Assert.Equal(3, slots.Count);
        Assert.DoesNotContain(slots, s => s.Start == new DateTime(2026, 8, 3, 9, 30, 0));
    }

    [Fact]
    public void Cancelled_appointments_do_not_block_slots()
    {
        var cancelled = Booked(new DateTime(2026, 8, 3, 9, 30, 0), 30);
        cancelled.Status = AppointmentStatus.Cancelled;

        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30, [Block(DayOfWeek.Monday, 9, 11)], [cancelled]);

        Assert.Equal(4, slots.Count);
    }

    [Fact]
    public void Handles_multiple_blocks_in_one_day()
    {
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30,
            [Block(DayOfWeek.Monday, 9, 10), Block(DayOfWeek.Monday, 14, 15)], []);

        Assert.Equal(4, slots.Count);
        Assert.Contains(slots, s => s.Start == new DateTime(2026, 8, 3, 14, 0, 0));
    }

    [Fact]
    public void Drops_partial_slot_that_would_overrun_the_block_end()
    {
        // 09:00-10:00 with 45-minute duration: only one slot fits (09:00), 09:45 would overrun
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 45, [Block(DayOfWeek.Monday, 9, 10)], []);

        Assert.Single(slots);
        Assert.Equal(new DateTime(2026, 8, 3, 9, 0, 0), slots[0].Start);
    }

    [Fact]
    public void Partially_overlapping_appointment_blocks_the_slot()
    {
        // A 30-min appointment at 09:15 overlaps both the 09:00 and 09:30 slots
        var slots = SlotCalculator.CalculateAvailableSlots(
            Monday, 30, [Block(DayOfWeek.Monday, 9, 11)],
            [Booked(new DateTime(2026, 8, 3, 9, 15, 0), 30)]);

        Assert.Equal(2, slots.Count);
        Assert.Equal(new DateTime(2026, 8, 3, 10, 0, 0), slots[0].Start);
    }
}
