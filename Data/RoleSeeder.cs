using Microsoft.AspNetCore.Identity;
using Serilog;

namespace JwtAuthApi.Data;

/// <summary>Seeds default application roles and an initial admin user on startup.</summary>
public static class RoleSeeder
{
    private static readonly string[] DefaultRoles = ["Admin", "User"];

    /// <summary>
    /// Ensures that the default roles exist and optionally creates a seed admin account.
    /// Call this from Program.cs after app.Build().
    /// </summary>
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Models.ApplicationUser>>();

        // ── Seed roles ──────────────────────────────────────────────────────────
        foreach (var role in DefaultRoles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(role));
                if (result.Succeeded)
                    Log.Information("Role '{Role}' created successfully.", role);
                else
                    Log.Warning("Failed to create role '{Role}': {Errors}", role,
                        string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }

        // ── Seed admin account (change credentials before production!) ──────────
        const string adminEmail = "admin@jwtauthapi.com";
        const string adminPassword = "Admin@123456!";

        var adminUser = await userManager.FindByEmailAsync(adminEmail);
        if (adminUser is null)
        {
            adminUser = new Models.ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "System Administrator",
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow
            };

            var result = await userManager.CreateAsync(adminUser, adminPassword);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(adminUser, "Admin");
                Log.Information("Admin seed account created: {Email}", adminEmail);
            }
            else
            {
                Log.Warning("Failed to create admin seed account: {Errors}",
                    string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
    }
}
