using ClinicBook.Application.Abstractions;
using ClinicBook.Domain;

namespace ClinicBook.Application.Auth;

public class AuthService(
    IIdentityService identity,
    ITokenService tokens,
    IPatientRepository patients,
    IUnitOfWork unitOfWork)
{
    private const string PatientRole = "Patient";

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        if (await identity.FindUserIdByEmailAsync(request.Email, ct) is not null)
            throw new ConflictException($"An account already exists for {request.Email}.");

        var existing = await patients.GetByEmailAsync(request.Email, ct);
        if (existing is not null && existing.UserId is not null)
            throw new ConflictException($"An account already exists for {request.Email}.");

        Patient patient = null!;
        string userId = null!;

        // User creation and patient linking must both succeed or neither should.
        await unitOfWork.ExecuteSerializableAsync(async token =>
        {
            userId = await identity.CreateUserAsync(request.Email, request.Password, PatientRole, token);

            if (existing is not null)
            {
                existing.UserId = userId;
                await patients.UpdateAsync(existing, token);
                patient = existing;
            }
            else
            {
                patient = new Patient
                {
                    Id = Guid.NewGuid(),
                    Name = request.Name,
                    Email = request.Email,
                    DateOfBirth = request.DateOfBirth,
                    UserId = userId,
                };
                await patients.AddAsync(patient, token);
            }
        }, ct);

        var roles = await identity.GetRolesAsync(userId, ct);
        var (jwt, expiresAt) = tokens.CreateToken(userId, request.Email, roles, patient.Id);
        return new AuthResponse(jwt, expiresAt, request.Email, patient.Id);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        // Never distinguish "no such user" from "wrong password".
        var userId = await identity.FindUserIdByEmailAsync(request.Email, ct)
            ?? throw new UnauthorizedException("Invalid email or password.");
        if (!await identity.CheckPasswordAsync(request.Email, request.Password, ct))
            throw new UnauthorizedException("Invalid email or password.");

        var roles = await identity.GetRolesAsync(userId, ct);
        var patient = await patients.GetByEmailAsync(request.Email, ct);
        var (jwt, expiresAt) = tokens.CreateToken(userId, request.Email, roles, patient?.Id);
        return new AuthResponse(jwt, expiresAt, request.Email, patient?.Id);
    }
}
