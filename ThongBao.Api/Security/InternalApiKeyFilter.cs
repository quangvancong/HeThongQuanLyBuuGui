using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ThongBao.Api.Security;

public sealed class InternalApiKeyFilter : IAsyncActionFilter
{
    public const string HeaderName = "X-Internal-Api-Key";
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    public InternalApiKeyFilter(IConfiguration configuration, IHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var configuredKey = _configuration["InternalAuth:ApiKey"];
        if (string.IsNullOrWhiteSpace(configuredKey))
        {
            if (_environment.IsDevelopment())
            {
                await next();
                return;
            }

            context.Result = new ObjectResult(new ProblemDetails
            {
                Title = "Service authentication is not configured.",
                Status = StatusCodes.Status503ServiceUnavailable
            })
            {
                StatusCode = StatusCodes.Status503ServiceUnavailable
            };
            return;
        }

        if (!context.HttpContext.Request.Headers.TryGetValue(HeaderName, out var suppliedKey) ||
            string.IsNullOrWhiteSpace(suppliedKey))
        {
            context.Result = new UnauthorizedObjectResult(new ProblemDetails
            {
                Title = "Thiếu khóa xác thực nội bộ (X-Internal-Api-Key).",
                Status = StatusCodes.Status401Unauthorized
            });
            return;
        }

        var expectedBytes = Encoding.UTF8.GetBytes(configuredKey);
        var actualBytes = Encoding.UTF8.GetBytes(suppliedKey.ToString());

        if (expectedBytes.Length != actualBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes))
        {
            context.Result = new UnauthorizedObjectResult(new ProblemDetails
            {
                Title = "Khóa xác thực nội bộ không hợp lệ.",
                Status = StatusCodes.Status401Unauthorized
            });
            return;
        }

        await next();
    }
}
