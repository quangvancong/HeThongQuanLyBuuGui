using System.ComponentModel.DataAnnotations;
using DuLieuChung.Models;

namespace QuanLyBuuGui.Api.DTOs;

public sealed class CreateShipmentRequest
{
    [Required(ErrorMessage = "Tên người gửi không được để trống.")]
    [MaxLength(150)]
    public string SenderName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Số điện thoại người gửi không được để trống.")]
    [RegularExpression(@"^[0-9+\-\s().]{8,20}$", ErrorMessage = "Số điện thoại người gửi không hợp lệ.")]
    [MaxLength(20)]
    public string SenderPhone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tên người nhận không được để trống.")]
    [MaxLength(150)]
    public string ReceiverName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Số điện thoại người nhận không được để trống.")]
    [RegularExpression(@"^[0-9+\-\s().]{8,20}$", ErrorMessage = "Số điện thoại người nhận không hợp lệ.")]
    [MaxLength(20)]
    public string ReceiverPhone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Địa chỉ gửi không được để trống.")]
    [MaxLength(500)]
    public string OriginAddress { get; set; } = string.Empty;

    [Required(ErrorMessage = "Địa chỉ nhận không được để trống.")]
    [MaxLength(500)]
    public string DestinationAddress { get; set; } = string.Empty;

    [Range(0.05, 500, ErrorMessage = "Khối lượng phải từ 0.05 kg đến 500 kg.")]
    public decimal WeightKg { get; set; } = 0.5m;

    public bool IsExpress { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }
}

public sealed class UpdateShipmentRequest
{
    [Required(ErrorMessage = "Tên người gửi không được để trống.")]
    [MaxLength(150)]
    public string SenderName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Số điện thoại người gửi không được để trống.")]
    [RegularExpression(@"^[0-9+\-\s().]{8,20}$", ErrorMessage = "Số điện thoại người gửi không hợp lệ.")]
    [MaxLength(20)]
    public string SenderPhone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tên người nhận không được để trống.")]
    [MaxLength(150)]
    public string ReceiverName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Số điện thoại người nhận không được để trống.")]
    [RegularExpression(@"^[0-9+\-\s().]{8,20}$", ErrorMessage = "Số điện thoại người nhận không hợp lệ.")]
    [MaxLength(20)]
    public string ReceiverPhone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Địa chỉ gửi không được để trống.")]
    [MaxLength(500)]
    public string OriginAddress { get; set; } = string.Empty;

    [Required(ErrorMessage = "Địa chỉ nhận không được để trống.")]
    [MaxLength(500)]
    public string DestinationAddress { get; set; } = string.Empty;

    [Range(0.05, 500, ErrorMessage = "Khối lượng phải từ 0.05 kg đến 500 kg.")]
    public decimal WeightKg { get; set; } = 0.5m;

    public bool IsExpress { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }
}

public sealed class UpdateShipmentStatusRequest
{
    [Required]
    public ShipmentStatus Status { get; set; }

    [Required(ErrorMessage = "Địa điểm cập nhật không được để trống.")]
    [MaxLength(300)]
    public string Location { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mô tả hành trình không được để trống.")]
    [MaxLength(1000)]
    public string Description { get; set; } = string.Empty;
}

public sealed class CancelShipmentRequest
{
    [MaxLength(300)]
    public string? Location { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập lý do hủy bưu gửi.")]
    [MaxLength(1000)]
    public string Reason { get; set; } = string.Empty;
}

public sealed class ShipmentQueryParameters
{
    public string? Search { get; set; }
    public ShipmentStatus? Status { get; set; }
    public bool? IsExpress { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 15;
}

public sealed record ShipmentEventResponse(
    int Id,
    string Status,
    string StatusDisplay,
    string Location,
    string Description,
    string? CreatedBy,
    DateTime Timestamp);

public sealed record ShipmentSummaryResponse(
    int Id,
    string TrackingCode,
    string SenderName,
    string SenderPhone,
    string ReceiverName,
    string ReceiverPhone,
    string OriginAddress,
    string DestinationAddress,
    decimal WeightKg,
    decimal ShippingFee,
    bool IsExpress,
    string? Note,
    string Status,
    string StatusDisplay,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? DeliveredAt);

public sealed record ShipmentDetailResponse(
    int Id,
    string TrackingCode,
    string SenderName,
    string SenderPhone,
    string ReceiverName,
    string ReceiverPhone,
    string OriginAddress,
    string DestinationAddress,
    decimal WeightKg,
    decimal ShippingFee,
    bool IsExpress,
    string? Note,
    string Status,
    string StatusDisplay,
    bool IsTerminal,
    IReadOnlyList<string> AllowedNextStatuses,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? DeliveredAt,
    IReadOnlyList<ShipmentEventResponse> Events);

public sealed record StatusOptionResponse(
    string Code,
    string DisplayName,
    bool IsTerminal,
    IReadOnlyList<string> AllowedNext);

public sealed record FeeEstimateResponse(
    decimal WeightKg,
    bool IsExpress,
    decimal ShippingFee,
    string Currency);

public sealed record ShipmentStatsResponse(
    int TotalShipments,
    int ActiveShipments,
    int DeliveredShipments,
    int FailedOrReturnedShipments,
    int CancelledShipments,
    decimal TotalShippingRevenue,
    IReadOnlyDictionary<string, int> ByStatus);
