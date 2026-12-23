using System.Text.Json.Serialization;
using DuLieuChung.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using MySqlConnector;
using QuanLyBuuGui.Api.Data;
using QuanLyBuuGui.Api.Options;
using QuanLyBuuGui.Api.Security;
using QuanLyBuuGui.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<NotificationApiOptions>(builder.Configuration.GetSection(NotificationApiOptions.SectionName));

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Quản Lý Bưu Gửi API",
        Version = "v1",
        Description = "REST API quản lý bưu gửi, hành trình vận chuyển, xác thực JWT và tích hợp dịch vụ thông báo."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Nhập JWT token lấy từ POST /api/auth/login"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        else if (builder.Environment.IsDevelopment())
        {
            policy.AllowAnyOrigin()
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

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

builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IShipmentService, ShipmentService>();

builder.Services.AddHttpClient<INotificationClient, NotificationClient>((sp, client) =>
{
    var options = builder.Configuration.GetSection(NotificationApiOptions.SectionName).Get<NotificationApiOptions>()
        ?? new NotificationApiOptions();

    if (!string.IsNullOrWhiteSpace(options.BaseUrl))
    {
        var baseUrl = options.BaseUrl.EndsWith('/') ? options.BaseUrl : $"{options.BaseUrl}/";
        client.BaseAddress = new Uri(baseUrl);
    }

    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 2, 30));
});

builder.Services.AddAuthentication(JwtAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, JwtAuthenticationHandler>(JwtAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/health/live", () => Results.Ok(new { status = "Healthy", service = "QuanLyBuuGui.Api" }));
app.MapGet("/health/ready", async (ApplicationDbContext db, CancellationToken cancellationToken) =>
    await db.Database.CanConnectAsync(cancellationToken)
        ? Results.Ok(new { status = "Healthy", service = "QuanLyBuuGui.Api" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

await DatabaseInitializer.InitializeAsync(app.Services, app.Configuration, app.Environment);

app.Run();
