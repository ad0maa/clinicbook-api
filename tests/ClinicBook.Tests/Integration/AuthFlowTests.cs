using System.Net;
using System.Net.Http.Json;
using ClinicBook.Application.Auth;

namespace ClinicBook.Tests.Integration;

public class AuthFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Unauthenticated_request_returns_401()
    {
        var response = await factory.CreateClient().GetAsync("/api/doctors");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_then_login_returns_a_working_token()
    {
        var email = $"login-{Guid.NewGuid():N}@example.com";
        var client = factory.CreateClient();

        var register = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Alex Smith",
            email,
            password = "Password1!pass",
            dateOfBirth = "1990-05-01",
        });
        register.EnsureSuccessStatusCode();

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Password1!pass" });
        login.EnsureSuccessStatusCode();
        var auth = await login.Content.ReadFromJsonAsync<AuthResponse>();

        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.NotNull(auth.PatientId);
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401()
    {
        var email = $"wrongpw-{Guid.NewGuid():N}@example.com";
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Alex Smith",
            email,
            password = "Password1!pass",
            dateOfBirth = "1990-05-01",
        });

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "NotThePassword1!" });

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Patient_calling_admin_endpoint_returns_403()
    {
        var (client, _) = await factory.CreatePatientClientAsync();

        var response = await client.PostAsJsonAsync("/api/doctors", new
        {
            name = "Dr Nope",
            specialty = "GP",
            appointmentDurationMinutes = 30,
            workingHours = Array.Empty<object>(),
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Patient_cannot_book_for_another_patient()
    {
        var admin = await factory.CreateAdminClientAsync();
        var doctor = await CreateDoctorAsync(admin);
        var (client, _) = await factory.CreatePatientClientAsync();
        var (_, otherPatientId) = await factory.CreatePatientClientAsync();

        var response = await client.PostAsJsonAsync("/api/appointments", new
        {
            doctorId = doctor,
            patientId = otherPatientId,
            startTime = NextMonday().ToDateTime(new TimeOnly(9, 0)),
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Patient_can_book_and_cancel_their_own_appointment()
    {
        var admin = await factory.CreateAdminClientAsync();
        var doctor = await CreateDoctorAsync(admin);
        var (client, patientId) = await factory.CreatePatientClientAsync();

        var booking = await client.PostAsJsonAsync("/api/appointments", new
        {
            doctorId = doctor,
            patientId,
            startTime = NextMonday().ToDateTime(new TimeOnly(10, 0)),
        });
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);

        var created = await booking.Content.ReadFromJsonAsync<AppointmentIdOnly>();
        var cancel = await client.PostAsync($"/api/appointments/{created!.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
    }

    [Fact]
    public async Task Patient_cannot_cancel_another_patients_appointment()
    {
        var admin = await factory.CreateAdminClientAsync();
        var doctor = await CreateDoctorAsync(admin);
        var (owner, ownerPatientId) = await factory.CreatePatientClientAsync();
        var (intruder, _) = await factory.CreatePatientClientAsync();

        var booking = await owner.PostAsJsonAsync("/api/appointments", new
        {
            doctorId = doctor,
            patientId = ownerPatientId,
            startTime = NextMonday().ToDateTime(new TimeOnly(11, 0)),
        });
        booking.EnsureSuccessStatusCode();
        var created = await booking.Content.ReadFromJsonAsync<AppointmentIdOnly>();

        var cancel = await intruder.PostAsync($"/api/appointments/{created!.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.Forbidden, cancel.StatusCode);
    }

    [Fact]
    public async Task Registration_links_to_an_existing_unlinked_patient()
    {
        var admin = await factory.CreateAdminClientAsync();
        var email = $"walkin-{Guid.NewGuid():N}@example.com";
        var created = await admin.PostAsJsonAsync("/api/patients", new
        {
            name = "Walk In",
            email,
            dateOfBirth = "1985-03-03",
        });
        created.EnsureSuccessStatusCode();
        var existing = await created.Content.ReadFromJsonAsync<PatientIdOnly>();

        var register = await factory.CreateClient().PostAsJsonAsync("/api/auth/register", new
        {
            name = "Walk In",
            email,
            password = "Password1!pass",
            dateOfBirth = "1985-03-03",
        });
        register.EnsureSuccessStatusCode();
        var auth = await register.Content.ReadFromJsonAsync<AuthResponse>();

        Assert.Equal(existing!.Id, auth!.PatientId);
    }

    private static async Task<Guid> CreateDoctorAsync(HttpClient admin)
    {
        var response = await admin.PostAsJsonAsync("/api/doctors", new
        {
            name = "Dr Chen",
            specialty = "GP",
            appointmentDurationMinutes = 30,
            workingHours = new[] { new { dayOfWeek = "Monday", startTime = "09:00", endTime = "12:00" } },
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DoctorIdOnly>())!.Id;
    }

    private static DateOnly NextMonday()
    {
        var day = DateOnly.FromDateTime(DateTime.Now).AddDays(7);
        while (day.DayOfWeek != DayOfWeek.Monday) day = day.AddDays(1);
        return day;
    }

    private record DoctorIdOnly(Guid Id);
    private record PatientIdOnly(Guid Id);
    private record AppointmentIdOnly(Guid Id);
}
