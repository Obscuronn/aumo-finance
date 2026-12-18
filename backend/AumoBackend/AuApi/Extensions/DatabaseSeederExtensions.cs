using AumoBackend.AuInfrastructure.Models;
namespace AumoBackend.AuApi.Extensions;

using System.Security.Claims;
using AumoBackend.AuApplication.Models;
using AumoBackend.AuInfrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

public static partial class DatabaseSeederExtensions
{
    private static readonly string[] DefaultRoles = ["Admin", "User", "Manager"];

    [LoggerMessage(EventId = 1001, Level = LogLevel.Error, Message = "Failed to run automatic database migration or seeding.")]
    private static partial void LogMigrationFailed(ILogger logger, Exception exception);

    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;

        try
        {
            var context = services.GetRequiredService<AppDbContext>();
            await context.Database.MigrateAsync();

            var roleManager = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

            foreach (var roleName in DefaultRoles)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    var role = new IdentityRole<Guid> { Name = roleName };
                    await roleManager.CreateAsync(role);

                    if (roleName == "Admin")
                    {
                        await roleManager.AddClaimAsync(role, new Claim("Permission", "Transaction.Approve"));
                        await roleManager.AddClaimAsync(role, new Claim("Permission", "User.Manage"));
                    }
                }
            }

            var initialAdminEmail = app.Configuration["AdminSettings:InitialAdminEmail"];
            if (!string.IsNullOrWhiteSpace(initialAdminEmail))
            {
                var adminUser = await userManager.FindByEmailAsync(initialAdminEmail);
                if (adminUser != null && !await userManager.IsInRoleAsync(adminUser, "Admin"))
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                }
            }
        }
        catch (Exception ex)
        {
            var logger = services.GetRequiredService<ILogger<Program>>();
            LogMigrationFailed(logger, ex);
        }
    }
}
