using DuLieuChung.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace QuanLyBuuGui.Api.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration, IHostEnvironment environment)
    {
        using var scope = services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();

        var autoMigrate = configuration.GetValue("Database:AutoMigrate", true);
        if (autoMigrate)
        {
            const int maxRetries = 10;
            for (var attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    await db.Database.MigrateAsync();
                    logger.LogInformation("Database migrations applied successfully.");
                    break;
                }
                catch (Exception ex) when (attempt < maxRetries)
                {
                    logger.LogWarning(ex, "Database migration attempt {Attempt}/{Max} failed; retrying in 3s...", attempt, maxRetries);
                    await Task.Delay(TimeSpan.FromSeconds(3));
                }
            }
        }

        await SeedAdminIfNeededAsync(db, passwordHasher, configuration, environment, logger);
    }

    private static async Task SeedAdminIfNeededAsync(
        ApplicationDbContext db,
        IPasswordHasher<AppUser> passwordHasher,
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger logger)
    {
        if (await db.AppUsers.AnyAsync())
        {
            return;
        }

        var username = (configuration["SeedAdmin:Username"] ?? "admin").Trim().ToLowerInvariant();
        var fullName = (configuration["SeedAdmin:FullName"] ?? "Quản trị viên Hệ thống").Trim();
        var email = (configuration["SeedAdmin:Email"] ?? "admin@buugui.local").Trim().ToLowerInvariant();
        var password = configuration["SeedAdmin:Password"];

        if (string.IsNullOrWhiteSpace(password))
        {
            if (environment.IsDevelopment())
            {
                password = "Admin@123456";
                logger.LogWarning("SeedAdmin:Password is not set. Using development-only password for '{Username}'.", username);
            }
            else
            {
                logger.LogWarning("No users exist and SeedAdmin:Password is not configured. Skipping initial admin seed.");
                return;
            }
        }

        var admin = new AppUser
        {
            Username = username,
            FullName = fullName,
            Email = email,
            Role = UserRole.Admin,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        admin.PasswordHash = passwordHasher.HashPassword(admin, password);

        db.AppUsers.Add(admin);
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded initial admin user '{Username}'.", username);
    }
}
