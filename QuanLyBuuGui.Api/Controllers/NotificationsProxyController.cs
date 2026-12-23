using DuLieuChung.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyBuuGui.Api.Services;

namespace QuanLyBuuGui.Api.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public sealed class NotificationsProxyController : ControllerBase
{
    private readonly INotificationClient _notificationClient;

    public NotificationsProxyController(INotificationClient notificationClient)
    {
        _notificationClient = notificationClient;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<NotificationRecord>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? trackingCode,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _notificationClient.GetNotificationsAsync(trackingCode, page, pageSize, cancellationToken);
        if (result is null)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new ProblemDetails
            {
                Title = "Không thể kết nối đến dịch vụ Thông báo (ThongBao.Api).",
                Status = StatusCodes.Status502BadGateway
            });
        }

        return Ok(result);
    }

    [HttpGet("stats")]
    public async Task<IActionResult> GetStats(CancellationToken cancellationToken)
    {
        var stats = await _notificationClient.GetStatsAsync(cancellationToken);
        if (stats is null)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new ProblemDetails
            {
                Title = "Không thể lấy thống kê từ dịch vụ Thông báo.",
                Status = StatusCodes.Status502BadGateway
            });
        }

        return Ok(stats);
    }
}
