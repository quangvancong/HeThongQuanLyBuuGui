namespace QuanLyBuuGui.Api.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "QuanLyBuuGui.Api";
    public string Audience { get; set; } = "QuanLyBuuGui.Client";
    public string SigningKey { get; set; } = string.Empty;
    public int ExpiresMinutes { get; set; } = 480;
}

public sealed class NotificationApiOptions
{
    public const string SectionName = "NotificationApi";

    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 5;
}
