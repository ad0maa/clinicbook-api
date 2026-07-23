using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using ClinicBook.Application.Patients;
using ClinicBook.Domain;
using NSubstitute;

namespace ClinicBook.Tests;

public class PatientServiceTests
{
    private readonly IPatientRepository _repo = Substitute.For<IPatientRepository>();
    private readonly PatientService _service;

    public PatientServiceTests() =>
        _service = new PatientService(_repo, new OwnershipTests.FakeCurrentUser { IsAdmin = true });

    private static CreatePatientRequest ValidRequest() => new()
    {
        Name = "Alex Smith",
        Email = "alex@example.com",
        DateOfBirth = new DateOnly(1990, 5, 1),
    };

    [Fact]
    public async Task CreateAsync_persists_patient()
    {
        _repo.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns((Patient?)null);

        var response = await _service.CreateAsync(ValidRequest());

        await _repo.Received(1).AddAsync(Arg.Is<Patient>(p => p!.Email == "alex@example.com"), Arg.Any<CancellationToken>());
        Assert.Equal("Alex Smith", response.Name);
    }

    [Fact]
    public async Task CreateAsync_rejects_duplicate_email_with_Conflict()
    {
        _repo.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>())
            .Returns(new Patient { Id = Guid.NewGuid(), Name = "Existing", Email = "alex@example.com" });

        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(ValidRequest()));
    }

    [Fact]
    public async Task GetByIdAsync_throws_NotFound_for_unknown_id()
    {
        _repo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Patient?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetByIdAsync(Guid.NewGuid()));
    }
}
