using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClinicBook.Application.Auth;
using ClinicBook.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace ClinicBook.Tests.Integration;

public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestJwtKey = "test-signing-key-for-integration-tests-only";
    public const string AdminEmail = "admin@clinicbook.test";
    public const string AdminPassword = "Admin123!pass";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    // Matches the API's serialization: camelCase properties and string enums
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:Key", TestJwtKey);
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Migrate before the host is built: startup seeding needs the Identity tables to exist,
        // and touching Services would build (and start) the host first.
        var options = new DbContextOptionsBuilder<ClinicBookDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;
        await using var db = new ClinicBookDbContext(options);
        await db.Database.MigrateAsync();
    }

    /// <summary>An HttpClient carrying the seeded admin's bearer token.</summary>
    public Task<HttpClient> CreateAdminClientAsync() => LoginClientAsync(AdminEmail, AdminPassword);

    /// <summary>Registers a fresh patient and returns their authenticated client plus patient id.</summary>
    public async Task<(HttpClient Client, Guid PatientId)> CreatePatientClientAsync(string? email = null)
    {
        email ??= $"patient-{Guid.NewGuid():N}@example.com";
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Test Patient",
            email,
            password = "Password1!pass",
            dateOfBirth = "1990-05-01",
        });
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth.PatientId!.Value);
    }

    private async Task<HttpClient> LoginClientAsync(string email, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
