
using System.ComponentModel.DataAnnotations;

namespace QuanLyBuuGui.Api.DTOs;

public class CreateShipmentRequest
{
    [Required(ErrorMessage = "Tên người gửi không được để trống.")]
    [MaxLength(150)]
    public string SenderName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tên người nhận không được để trống.")]
    [MaxLength(150)]
    public string ReceiverName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Số điện thoại người nhận không được để trống.")]
    [Phone(ErrorMessage = "Số điện thoại không hợp lệ.")]
    [MaxLength(20)]
    public string ReceiverPhone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Địa chỉ gửi không được để trống.")]
    [MaxLength(500)]
    public string OriginAddress { get; set; } = string.Empty;

    [Required(ErrorMessage = "Địa chỉ nhận không được để trống.")]
    [MaxLength(500)]
    public string DestinationAddress { get; set; } = string.Empty;
}
