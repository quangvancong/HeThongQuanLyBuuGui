using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace QuanLyBuuGui.Api.Data;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
        var server = Environment.GetEnvironmentVariable("Database__Host") ?? "127.0.0.1";
        var port = Environment.GetEnvironmentVariable("Database__Port") ?? "3307";
        var db = Environment.GetEnvironmentVariable("Database__Name") ?? "buugui";
        var user = Environment.GetEnvironmentVariable("Database__User") ?? "buugui_app";
        var password = Environment.GetEnvironmentVariable("Database__Password") ?? "design-time-only";

        var connectionString = $"Server={server};Port={port};Database={db};User ID={user};Password={password};";
        optionsBuilder.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 4, 0)));

        return new ApplicationDbContext(optionsBuilder.Options);
    }
}
