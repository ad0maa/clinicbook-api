using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ClinicBook.Application.Abstractions;

namespace ClinicBook.Api;

public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public string? UserId => User?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
        ?? User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    public Guid? PatientId =>
        Guid.TryParse(User?.FindFirst("patientId")?.Value, out var id) ? id : null;

    public bool IsAdmin => User?.IsInRole("Admin") ?? false;
}
