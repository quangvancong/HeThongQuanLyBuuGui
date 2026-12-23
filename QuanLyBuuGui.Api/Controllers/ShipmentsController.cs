using DuLieuChung.Contracts;
using DuLieuChung.Models;
using DuLieuChung.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyBuuGui.Api.DTOs;
using QuanLyBuuGui.Api.Services;

namespace QuanLyBuuGui.Api.Controllers;

[ApiController]
[Route("api/shipments")]
public sealed class ShipmentsController : ControllerBase
{
    private readonly IShipmentService _shipmentService;

    public ShipmentsController(IShipmentService shipmentService)
    {
        _shipmentService = shipmentService;
    }

    // Public: Tra cứu vận đơn công khai (không cần đăng nhập)
    [HttpGet("track/{trackingCode}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ShipmentDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ShipmentDetailResponse>> Track(
        string trackingCode,
        CancellationToken cancellationToken)
    {
        var shipment = await _shipmentService.GetByTrackingCodeAsync(trackingCode, cancellationToken);
        if (shipment is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = $"Không tìm thấy bưu gửi với mã '{trackingCode.Trim().ToUpperInvariant()}'.",
                Status = StatusCodes.Status404NotFound
            });
        }

        return Ok(shipment);
    }

    // Public: Tính cước phí dự kiến
    [HttpGet("estimate-fee")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FeeEstimateResponse), StatusCodes.Status200OK)]
    public ActionResult<FeeEstimateResponse> EstimateFee(
        [FromQuery] decimal weightKg = 0.5m,
        [FromQuery] bool isExpress = false)
    {
        if (weightKg is < 0.05m or > 500m)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Khối lượng phải từ 0.05 kg đến 500 kg.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var fee = ShippingFeeCalculator.Calculate(weightKg, isExpress);
        return Ok(new FeeEstimateResponse(Math.Round(weightKg, 2), isExpress, fee, "VND"));
    }

    // Public: Danh mục trạng thái & luật chuyển trạng thái
    [HttpGet("statuses")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<StatusOptionResponse>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<StatusOptionResponse>> GetStatuses()
    {
        var list = Enum.GetValues<ShipmentStatus>()
            .Select(s => new StatusOptionResponse(
                s.ToString(),
                ShipmentStatusRules.GetDisplayName(s),
                ShipmentStatusRules.IsTerminal(s),
                ShipmentStatusRules.GetAllowedNextStatuses(s).Select(x => x.ToString()).ToList()))
            .ToList();

        return Ok(list);
    }

    // Protected: Danh sách bưu gửi (tìm kiếm, lọc, phân trang)
    [HttpGet]
    [Authorize]
    [ProducesResponseType(typeof(PagedResult<ShipmentSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ShipmentSummaryResponse>>> GetAll(
        [FromQuery] ShipmentQueryParameters query,
        CancellationToken cancellationToken)
    {
        var result = await _shipmentService.QueryAsync(query, cancellationToken);
        return Ok(result);
    }

    // Protected: Thống kê tổng quan
    [HttpGet("stats")]
    [Authorize]
    [ProducesResponseType(typeof(ShipmentStatsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<ShipmentStatsResponse>> GetStats(CancellationToken cancellationToken)
    {
        var stats = await _shipmentService.GetStatsAsync(cancellationToken);
        return Ok(stats);
    }

    // Protected: Xem chi tiết bưu gửi
    [HttpGet("{trackingCode}")]
    [Authorize]
    [ProducesResponseType(typeof(ShipmentDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ShipmentDetailResponse>> GetByTrackingCode(
        string trackingCode,
        CancellationToken cancellationToken)
    {
        var shipment = await _shipmentService.GetByTrackingCodeAsync(trackingCode, cancellationToken);
        if (shipment is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = $"Không tìm thấy bưu gửi với mã '{trackingCode.Trim().ToUpperInvariant()}'.",
                Status = StatusCodes.Status404NotFound
            });
        }

        return Ok(shipment);
    }

    // Protected: Tạo bưu gửi mới
    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(ShipmentDetailResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateShipmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _shipmentService.CreateAsync(request, User.Identity?.Name, cancellationToken);
        if (!result.IsSuccess)
        {
            return ToProblemResult(result.ErrorKind, result.ErrorMessage);
        }

        return CreatedAtAction(
            nameof(GetByTrackingCode),
            new { trackingCode = result.Data!.TrackingCode },
            result.Data);
    }

    // Protected: Cập nhật thông tin bưu gửi
    [HttpPut("{trackingCode}")]
    [Authorize]
    [ProducesResponseType(typeof(ShipmentDetailResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(
        string trackingCode,
        [FromBody] UpdateShipmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _shipmentService.UpdateAsync(trackingCode, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Data) : ToProblemResult(result.ErrorKind, result.ErrorMessage);
    }

    // Protected: Thêm sự kiện / cập nhật trạng thái hành trình
    [HttpPost("{trackingCode}/events")]
    [Authorize]
    [ProducesResponseType(typeof(ShipmentDetailResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> AddEvent(
        string trackingCode,
        [FromBody] UpdateShipmentStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _shipmentService.AddEventAsync(trackingCode, request, User.Identity?.Name, cancellationToken);
        return result.IsSuccess ? Ok(result.Data) : ToProblemResult(result.ErrorKind, result.ErrorMessage);
    }

    // Protected: Hủy bưu gửi
    [HttpPost("{trackingCode}/cancel")]
    [Authorize]
    [ProducesResponseType(typeof(ShipmentDetailResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(
        string trackingCode,
        [FromBody] CancelShipmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _shipmentService.CancelAsync(trackingCode, request, User.Identity?.Name, cancellationToken);
        return result.IsSuccess ? Ok(result.Data) : ToProblemResult(result.ErrorKind, result.ErrorMessage);
    }

    // Admin only: Xóa vĩnh viễn bưu gửi
    [HttpDelete("{trackingCode}")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(string trackingCode, CancellationToken cancellationToken)
    {
        var result = await _shipmentService.DeleteAsync(trackingCode, cancellationToken);
        return result.IsSuccess ? NoContent() : ToProblemResult(result.ErrorKind, result.ErrorMessage);
    }

    private IActionResult ToProblemResult(ServiceErrorKind kind, string? message)
    {
        var status = kind switch
        {
            ServiceErrorKind.NotFound => StatusCodes.Status404NotFound,
            ServiceErrorKind.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };

        return StatusCode(status, new ProblemDetails
        {
            Title = message ?? "Yêu cầu không hợp lệ.",
            Status = status
        });
    }
}
