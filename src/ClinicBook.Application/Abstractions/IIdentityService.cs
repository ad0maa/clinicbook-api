namespace ClinicBook.Application.Abstractions;

public interface IIdentityService
{
    Task<string?> FindUserIdByEmailAsync(string email, CancellationToken ct = default);
    Task<string> CreateUserAsync(string email, string password, string role, CancellationToken ct = default);
    Task<bool> CheckPasswordAsync(string email, string password, CancellationToken ct = default);
    Task<IList<string>> GetRolesAsync(string userId, CancellationToken ct = default);
}
