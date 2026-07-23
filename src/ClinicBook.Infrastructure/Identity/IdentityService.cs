using ClinicBook.Application;
using ClinicBook.Application.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace ClinicBook.Infrastructure.Identity;

public class IdentityService(UserManager<ApplicationUser> users) : IIdentityService
{
    public async Task<string?> FindUserIdByEmailAsync(string email, CancellationToken ct = default) =>
        (await users.FindByEmailAsync(email))?.Id;

    public async Task<string> CreateUserAsync(string email, string password, string role, CancellationToken ct = default)
    {
        var user = new ApplicationUser { UserName = email, Email = email };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new RuleViolationException(string.Join("; ", result.Errors.Select(e => e.Description)));

        await users.AddToRoleAsync(user, role);
        return user.Id;
    }

    public async Task<bool> CheckPasswordAsync(string email, string password, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(email);
        return user is not null && await users.CheckPasswordAsync(user, password);
    }

    public async Task<IList<string>> GetRolesAsync(string userId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId);
        return user is null ? [] : await users.GetRolesAsync(user);
    }
}
