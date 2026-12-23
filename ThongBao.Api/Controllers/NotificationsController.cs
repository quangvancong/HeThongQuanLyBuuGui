using System.Net.Http.Json;
using DuLieuChung.Contracts;
using Microsoft.AspNetCore.Mvc;
using ThongBao.Api.Security;
using ThongBao.Api.Services;

namespace ThongBao.Api.Controllers;

[ApiController]
[Route("api/notifications")]
[ServiceFilter(typeof(InternalApiKeyFilter))]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationStore _store;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<NotificationsController> _logger;

    public NotificationsController(
        INotificationStore store,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<NotificationsController> logger)
    {
        _store = store;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("send")]
    [ProducesResponseType(typeof(NotificationSendResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Send(
        [FromBody] SendNotificationRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.TrackingCode) ||
            string.IsNullOrWhiteSpace(request.RecipientPhone) ||
            string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "TrackingCode, RecipientPhone và Message là bắt buộc.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var normalizedChannel = string.IsNullOrWhiteSpace(request.Channel)
            ? "SMS"
            : request.Channel.Trim().ToUpperInvariant();

        var deliveryState = "Logged";
        var webhookUrl = _configuration["Notifications:WebhookUrl"];
        if (!string.IsNullOrWhiteSpace(webhookUrl))
        {
            deliveryState = await TrySendWebhookAsync(webhookUrl, request, normalizedChannel, cancellationToken);
        }

        var record = new NotificationRecord(
            Id: Guid.NewGuid(),
            TrackingCode: request.TrackingCode.Trim().ToUpperInvariant(),
            RecipientName: request.RecipientName.Trim(),
            RecipientPhone: request.RecipientPhone.Trim(),
            Status: request.Status.Trim(),
            StatusDisplay: request.StatusDisplay.Trim(),
            Location: request.Location.Trim(),
            Message: request.Message.Trim(),
            Channel: normalizedChannel,
            DeliveryState: deliveryState,
            CreatedAt: DateTime.UtcNow);

        await _store.AddAsync(record, cancellationToken);

        _logger.LogInformation(
            "Notification {NotificationId} ({Channel}/{State}) for tracking {TrackingCode} -> {RecipientPhone}: {Message}",
            record.Id, record.Channel, record.DeliveryState, record.TrackingCode, record.RecipientPhone, record.Message);

        return Accepted(new NotificationSendResponse(Accepted: true, Notification: record));
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<NotificationRecord>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<NotificationRecord>>> GetAll(
        [FromQuery] string? trackingCode,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _store.QueryAsync(trackingCode, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpGet("stats")]
    [ProducesResponseType(typeof(NotificationStatsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationStatsResponse>> GetStats(CancellationToken cancellationToken)
    {
        var stats = await _store.GetStatsAsync(cancellationToken);
        return Ok(stats);
    }

    private async Task<string> TrySendWebhookAsync(
        string webhookUrl,
        SendNotificationRequest request,
        string channel,
        CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("webhook");
            using var response = await client.PostAsJsonAsync(webhookUrl, new
            {
                trackingCode = request.TrackingCode,
                recipientName = request.RecipientName,
                recipientPhone = request.RecipientPhone,
                recipientEmail = request.RecipientEmail,
                status = request.Status,
                statusDisplay = request.StatusDisplay,
                location = request.Location,
                message = request.Message,
                channel,
                timestamp = DateTime.UtcNow
            }, cancellationToken);

            return response.IsSuccessStatusCode ? "WebhookSent" : "WebhookFailed";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Webhook dispatch failed for tracking {TrackingCode}", request.TrackingCode);
            return "WebhookFailed";
        }
    }
}
