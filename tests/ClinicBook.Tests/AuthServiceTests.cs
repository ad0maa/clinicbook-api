using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using ClinicBook.Application.Auth;
using ClinicBook.Domain;
using NSubstitute;

namespace ClinicBook.Tests;

public class AuthServiceTests
{
    private readonly IIdentityService _identity = Substitute.For<IIdentityService>();
    private readonly ITokenService _tokens = Substitute.For<ITokenService>();
    private readonly IPatientRepository _patients = Substitute.For<IPatientRepository>();
    private readonly AuthService _service;

    public AuthServiceTests()
    {
        _service = new AuthService(
            _identity, _tokens, _patients, new AppointmentServiceTests.ImmediateUnitOfWork());
        _tokens.CreateToken(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IEnumerable<string>>(), Arg.Any<Guid?>())
            .Returns(("token", new DateTime(2026, 8, 1, 12, 0, 0)));
        _identity.CreateUserAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("user-1");
        _identity.GetRolesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(["Patient"]);
        // NSubstitute returns "" rather than null for unstubbed string returns
        _identity.FindUserIdByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((string?)null);
    }

    private static RegisterRequest Registration() => new()
    {
        Name = "Alex Smith",
        Email = "alex@example.com",
        Password = "Password1!",
        DateOfBirth = new DateOnly(1990, 5, 1),
    };

    [Fact]
    public async Task RegisterAsync_creates_user_and_patient_when_email_is_new()
    {
        _patients.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns((Patient?)null);

        var response = await _service.RegisterAsync(Registration());

        await _patients.Received(1).AddAsync(
            Arg.Is<Patient>(p => p!.Email == "alex@example.com" && p.UserId == "user-1"),
            Arg.Any<CancellationToken>());
        Assert.Equal("token", response.Token);
    }

    [Fact]
    public async Task RegisterAsync_links_existing_unlinked_patient()
    {
        var existing = new Patient
        {
            Id = Guid.NewGuid(),
            Name = "Alex Smith",
            Email = "alex@example.com",
            UserId = null,
        };
        _patients.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns(existing);

        var response = await _service.RegisterAsync(Registration());

        Assert.Equal("user-1", existing.UserId);
        await _patients.Received(1).UpdateAsync(existing, Arg.Any<CancellationToken>());
        await _patients.DidNotReceive().AddAsync(Arg.Any<Patient>(), Arg.Any<CancellationToken>());
        Assert.Equal(existing.Id, response.PatientId);
    }

    [Fact]
    public async Task RegisterAsync_rejects_email_already_linked_to_another_user()
    {
        _patients.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>())
            .Returns(new Patient { Id = Guid.NewGuid(), Name = "Alex", Email = "alex@example.com", UserId = "someone-else" });

        await Assert.ThrowsAsync<ConflictException>(() => _service.RegisterAsync(Registration()));
    }

    [Fact]
    public async Task RegisterAsync_rejects_email_that_already_has_an_account()
    {
        _identity.FindUserIdByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns("existing-user");

        await Assert.ThrowsAsync<ConflictException>(() => _service.RegisterAsync(Registration()));
    }

    [Fact]
    public async Task LoginAsync_returns_token_for_valid_credentials()
    {
        _identity.FindUserIdByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns("user-1");
        _identity.CheckPasswordAsync("alex@example.com", "Password1!", Arg.Any<CancellationToken>()).Returns(true);
        _patients.GetByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns((Patient?)null);

        var response = await _service.LoginAsync(new LoginRequest { Email = "alex@example.com", Password = "Password1!" });

        Assert.Equal("token", response.Token);
    }

    [Fact]
    public async Task LoginAsync_throws_Unauthorized_for_wrong_password()
    {
        _identity.FindUserIdByEmailAsync("alex@example.com", Arg.Any<CancellationToken>()).Returns("user-1");
        _identity.CheckPasswordAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        await Assert.ThrowsAsync<UnauthorizedException>(
            () => _service.LoginAsync(new LoginRequest { Email = "alex@example.com", Password = "wrong" }));
    }

    [Fact]
    public async Task LoginAsync_throws_Unauthorized_for_unknown_email()
    {
        _identity.FindUserIdByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((string?)null);

        await Assert.ThrowsAsync<UnauthorizedException>(
            () => _service.LoginAsync(new LoginRequest { Email = "nobody@example.com", Password = "whatever" }));
    }
}
