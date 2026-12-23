using System.Text.Json.Serialization;
using Microsoft.OpenApi.Models;
using ThongBao.Api.Security;
using ThongBao.Api.Services;

var builder = WebApplication.CreateBuilder(args);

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
        Title = "Thông Báo API - Hệ thống quản lý bưu gửi",
        Version = "v1",
        Description = "Microservice tiếp nhận và lưu lịch sử thông báo hành trình bưu gửi."
    });

    options.AddSecurityDefinition("InternalApiKey", new OpenApiSecurityScheme
    {
        Name = InternalApiKeyFilter.HeaderName,
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Description = "Khóa xác thực nội bộ giữa các microservice."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "InternalApiKey" }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddScoped<InternalApiKeyFilter>();
builder.Services.AddSingleton<INotificationStore, FileNotificationStore>();
builder.Services.AddHttpClient("webhook", client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapGet("/health/live", () => Results.Ok(new { status = "Healthy", service = "ThongBao.Api" }));
app.MapGet("/health/ready", async (INotificationStore store, CancellationToken cancellationToken) =>
    await store.IsHealthyAsync(cancellationToken)
        ? Results.Ok(new { status = "Healthy", service = "ThongBao.Api" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.Run();
