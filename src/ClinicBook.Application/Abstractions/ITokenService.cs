namespace ClinicBook.Application.Abstractions;

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateToken(
        string userId, string email, IEnumerable<string> roles, Guid? patientId);
}
