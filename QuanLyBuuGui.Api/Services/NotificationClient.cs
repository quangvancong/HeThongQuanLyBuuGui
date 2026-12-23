using System.Net.Http.Json;
using System.Web;
using DuLieuChung.Contracts;
using Microsoft.Extensions.Options;
using QuanLyBuuGui.Api.Options;

namespace QuanLyBuuGui.Api.Services;

public interface INotificationClient
{
    Task SendShipmentNotificationAsync(SendNotificationRequest request, CancellationToken cancellationToken);
    Task<PagedResult<NotificationRecord>?> GetNotificationsAsync(string? trackingCode, int page, int pageSize, CancellationToken cancellationToken);
    Task<object?> GetStatsAsync(CancellationToken cancellationToken);
}

public sealed class NotificationClient : INotificationClient
{
    private readonly HttpClient _httpClient;
    private readonly NotificationApiOptions _options;
    private readonly ILogger<NotificationClient> _logger;

    public NotificationClient(
        HttpClient httpClient,
        IOptions<NotificationApiOptions> options,
        ILogger<NotificationClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendShipmentNotificationAsync(SendNotificationRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            return;
        }

        try
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "api/notifications/send")
            {
                Content = JsonContent.Create(request)
            };
            AttachApiKey(httpRequest);

            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Notification API returned {StatusCode} for tracking {TrackingCode}.",
                    response.StatusCode, request.TrackingCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to send notification for tracking {TrackingCode}. Shipment operation remains successful.",
                request.TrackingCode);
        }
    }

    public async Task<PagedResult<NotificationRecord>?> GetNotificationsAsync(
        string? trackingCode,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            return null;
        }

        var query = HttpUtility.ParseQueryString(string.Empty);
        if (!string.IsNullOrWhiteSpace(trackingCode))
        {
            query["trackingCode"] = trackingCode.Trim();
        }
        query["page"] = Math.Max(1, page).ToString();
        query["pageSize"] = Math.Clamp(pageSize, 1, 100).ToString();

        try
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Get, $"api/notifications?{query}");
            AttachApiKey(httpRequest);

            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Notification API query returned {StatusCode}.", response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<PagedResult<NotificationRecord>>(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to query Notification API.");
            return null;
        }
    }

    public async Task<object?> GetStatsAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            return null;
        }

        try
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Get, "api/notifications/stats");
            AttachApiKey(httpRequest);

            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadFromJsonAsync<object>(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch notification stats.");
            return null;
        }
    }

    private void AttachApiKey(HttpRequestMessage request)
    {
        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            request.Headers.TryAddWithoutValidation("X-Internal-Api-Key", _options.ApiKey);
        }
    }
}
