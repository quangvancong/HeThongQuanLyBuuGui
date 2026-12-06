using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using QuanLyBuuGui.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var databaseConnection = new MySqlConnectionStringBuilder
{
    Server = builder.Configuration["Database:Host"]
        ?? throw new InvalidOperationException("Missing configuration: Database:Host."),
    Port = builder.Configuration.GetValue<uint>("Database:Port", 3306),
    Database = builder.Configuration["Database:Name"]
        ?? throw new InvalidOperationException("Missing configuration: Database:Name."),
    UserID = builder.Configuration["Database:User"]
        ?? throw new InvalidOperationException("Missing configuration: Database:User."),
    Password = builder.Configuration["Database:Password"]
        ?? throw new InvalidOperationException("Missing configuration: Database:Password.")
}.ConnectionString;

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(databaseConnection, new MySqlServerVersion(new Version(8, 4, 0))));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthorization();

app.MapControllers();
app.MapGet("/health/live", () => Results.Ok(new { status = "Healthy" }));
app.MapGet("/health/ready", async (ApplicationDbContext db, CancellationToken cancellationToken) =>
    await db.Database.CanConnectAsync(cancellationToken)
        ? Results.Ok(new { status = "Healthy" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.Run();
