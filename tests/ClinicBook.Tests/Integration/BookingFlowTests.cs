using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClinicBook.Application.Appointments;
using ClinicBook.Application.Doctors;
using ClinicBook.Application.Patients;

namespace ClinicBook.Tests.Integration;

public class BookingFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private HttpClient _client = null!;

    // Everything here runs as the admin, who may act on any patient's behalf.
    public async Task InitializeAsync() => _client = await factory.CreateAdminClientAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // Match the API's serialization: camelCase properties and string enums
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    // Next Monday from "today", far enough out that the 24h/past rules never interfere
    private static readonly DateOnly BookingDate = NextMonday();
    private static readonly DateTime SlotStart = BookingDate.ToDateTime(new TimeOnly(9, 0));

    private static DateOnly NextMonday()
    {
        var day = DateOnly.FromDateTime(DateTime.Now).AddDays(7);
        while (day.DayOfWeek != DayOfWeek.Monday) day = day.AddDays(1);
        return day;
    }

    private async Task<DoctorResponse> CreateDoctorAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/doctors", new
        {
            name = "Dr Chen",
            specialty = "GP",
            appointmentDurationMinutes = 30,
            workingHours = new[] { new { dayOfWeek = "Monday", startTime = "09:00", endTime = "12:00" } },
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DoctorResponse>(JsonOptions))!;
    }

    private async Task<PatientResponse> CreatePatientAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/patients", new
        {
            name = "Alex Smith",
            email,
            dateOfBirth = "1990-05-01",
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PatientResponse>(JsonOptions))!;
    }

    [Fact]
    public async Task Full_booking_flow_works_end_to_end()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreatePatientAsync($"flow-{Guid.NewGuid():N}@example.com");

        // Slots exist before booking
        var slots = await _client.GetFromJsonAsync<List<TimeSlot>>(
            $"/api/doctors/{doctor.Id}/slots?date={BookingDate:yyyy-MM-dd}", JsonOptions);
        Assert.NotNull(slots);
        Assert.Contains(slots, s => s.Start == SlotStart);

        // Book the 09:00 slot
        var booking = await _client.PostAsJsonAsync("/api/appointments", new
        {
            doctorId = doctor.Id,
            patientId = patient.Id,
            startTime = SlotStart,
            reason = "Check-up",
        });
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);

        // The slot is no longer offered
        var slotsAfter = await _client.GetFromJsonAsync<List<TimeSlot>>(
            $"/api/doctors/{doctor.Id}/slots?date={BookingDate:yyyy-MM-dd}", JsonOptions);
        Assert.DoesNotContain(slotsAfter!, s => s.Start == SlotStart);
    }

    [Fact]
    public async Task Double_booking_same_slot_returns_409()
    {
        var doctor = await CreateDoctorAsync();
        var patient1 = await CreatePatientAsync($"dbl1-{Guid.NewGuid():N}@example.com");
        var patient2 = await CreatePatientAsync($"dbl2-{Guid.NewGuid():N}@example.com");
        var slotStart = BookingDate.ToDateTime(new TimeOnly(10, 0));

        var first = await _client.PostAsJsonAsync("/api/appointments",
            new { doctorId = doctor.Id, patientId = patient1.Id, startTime = slotStart });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _client.PostAsJsonAsync("/api/appointments",
            new { doctorId = doctor.Id, patientId = patient2.Id, startTime = slotStart });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Concurrent_bookings_of_same_slot_only_one_succeeds()
    {
        var doctor = await CreateDoctorAsync();
        var patient1 = await CreatePatientAsync($"race1-{Guid.NewGuid():N}@example.com");
        var patient2 = await CreatePatientAsync($"race2-{Guid.NewGuid():N}@example.com");
        var slotStart = BookingDate.ToDateTime(new TimeOnly(11, 0));

        var attempts = await Task.WhenAll(
            _client.PostAsJsonAsync("/api/appointments",
                new { doctorId = doctor.Id, patientId = patient1.Id, startTime = slotStart }),
            _client.PostAsJsonAsync("/api/appointments",
                new { doctorId = doctor.Id, patientId = patient2.Id, startTime = slotStart }));

        Assert.Single(attempts, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(attempts, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Booking_off_grid_time_returns_422()
    {
        var doctor = await CreateDoctorAsync();
        var patient = await CreatePatientAsync($"grid-{Guid.NewGuid():N}@example.com");

        var response = await _client.PostAsJsonAsync("/api/appointments", new
        {
            doctorId = doctor.Id,
            patientId = patient.Id,
            startTime = BookingDate.ToDateTime(new TimeOnly(9, 10)),
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Duplicate_patient_email_returns_409()
    {
        var email = $"dupe-{Guid.NewGuid():N}@example.com";
        await CreatePatientAsync(email);

        var response = await _client.PostAsJsonAsync("/api/patients",
            new { name = "Someone Else", email, dateOfBirth = "1985-01-01" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
