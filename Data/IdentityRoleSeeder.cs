using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HER.Data;

public sealed class IdentityRoleSeeder(
    RoleManager<IdentityRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IConfiguration configuration,
    ILogger<IdentityRoleSeeder> logger)
{
    public async Task InitializeAsync()
    {
        await EnsureRoleExistsAsync(ApplicationRoles.Admin);
        await EnsureRoleExistsAsync(ApplicationRoles.Customer);
        await AssignConfiguredAdminAsync();
        await AssignCustomerRoleToExistingUsersAsync();
    }

    private async Task EnsureRoleExistsAsync(string roleName)
    {
        if (await roleManager.RoleExistsAsync(roleName))
            return;

        var result = await roleManager.CreateAsync(new IdentityRole(roleName));
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not create the {roleName} role: {string.Join(", ", result.Errors.Select(error => error.Description))}");
        }

        logger.LogInformation("Created the {RoleName} Identity role.", roleName);
    }

    private async Task AssignConfiguredAdminAsync()
    {
        var adminEmail = configuration["AdminBootstrap:Email"]?.Trim();
        if (string.IsNullOrWhiteSpace(adminEmail))
            return;

        var adminUser = await userManager.FindByEmailAsync(adminEmail)
            ?? throw new InvalidOperationException(
                "AdminBootstrap:Email does not match an existing account. Create and confirm that account before configuring it as an administrator.");

        if (!await userManager.IsEmailConfirmedAsync(adminUser))
        {
            ;
        }

        if (await userManager.IsInRoleAsync(adminUser, ApplicationRoles.Admin))
            return;

        var result = await userManager.AddToRoleAsync(adminUser, ApplicationRoles.Admin);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not assign the Admin role to the configured account: {string.Join(", ", result.Errors.Select(error => error.Description))}");
        }

        logger.LogWarning("Granted the Admin role to the account configured in AdminBootstrap:Email.");
    }

    private async Task AssignCustomerRoleToExistingUsersAsync()
    {
        var adminIds = (await userManager.GetUsersInRoleAsync(ApplicationRoles.Admin))
            .Select(user => user.Id)
            .ToHashSet(StringComparer.Ordinal);
        var customerIds = (await userManager.GetUsersInRoleAsync(ApplicationRoles.Customer))
            .Select(user => user.Id)
            .ToHashSet(StringComparer.Ordinal);
        var existingUsers = await userManager.Users.ToListAsync();

        foreach (var user in existingUsers)
        {
            if (adminIds.Contains(user.Id) || customerIds.Contains(user.Id))
                continue;

            var result = await userManager.AddToRoleAsync(user, ApplicationRoles.Customer);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not assign the Customer role to an existing account: {string.Join(", ", result.Errors.Select(error => error.Description))}");
            }

            logger.LogInformation("Assigned the Customer role to an existing account.");
        }
    }
}
