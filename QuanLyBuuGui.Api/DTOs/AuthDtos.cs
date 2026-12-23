using System.ComponentModel.DataAnnotations;
using DuLieuChung.Models;

namespace QuanLyBuuGui.Api.DTOs;

public sealed class LoginRequest
{
    [Required(ErrorMessage = "Tên đăng nhập không được để trống.")]
    [MaxLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mật khẩu không được để trống.")]
    [MaxLength(200)]
    public string Password { get; set; } = string.Empty;
}

public sealed record UserSummaryDto(
    int Id,
    string Username,
    string FullName,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAt);

public sealed record LoginResponse(
    string AccessToken,
    string TokenType,
    DateTime ExpiresAt,
    UserSummaryDto User);

public sealed class CreateUserRequest
{
    [Required(ErrorMessage = "Tên đăng nhập không được để trống.")]
    [MinLength(3, ErrorMessage = "Tên đăng nhập tối thiểu 3 ký tự.")]
    [MaxLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Họ tên không được để trống.")]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email không được để trống.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [MaxLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mật khẩu không được để trống.")]
    [MinLength(8, ErrorMessage = "Mật khẩu tối thiểu 8 ký tự.")]
    [MaxLength(200)]
    public string Password { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Staff;
}

public sealed class UpdateUserStatusRequest
{
    public bool IsActive { get; set; }
}

public sealed class ChangePasswordRequest
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [MinLength(8, ErrorMessage = "Mật khẩu mới tối thiểu 8 ký tự.")]
    [MaxLength(200)]
    public string NewPassword { get; set; } = string.Empty;
}
