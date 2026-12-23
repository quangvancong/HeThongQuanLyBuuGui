using System.Security.Claims;
using DuLieuChung.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBuuGui.Api.Data;
using QuanLyBuuGui.Api.DTOs;

namespace QuanLyBuuGui.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = nameof(UserRole.Admin))]
public sealed class UsersController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IPasswordHasher<AppUser> _passwordHasher;

    public UsersController(ApplicationDbContext db, IPasswordHasher<AppUser> passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<UserSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserSummaryDto>>> GetAll(CancellationToken cancellationToken)
    {
        var users = await _db.AppUsers
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAt)
            .Select(u => new UserSummaryDto(u.Id, u.Username, u.FullName, u.Email, u.Role.ToString(), u.IsActive, u.CreatedAt))
            .ToListAsync(cancellationToken);

        return Ok(users);
    }

    [HttpPost]
    [ProducesResponseType(typeof(UserSummaryDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest request, CancellationToken cancellationToken)
    {
        var normalizedUsername = request.Username.Trim().ToLowerInvariant();
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var exists = await _db.AppUsers.AnyAsync(
            u => u.Username == normalizedUsername || u.Email == normalizedEmail,
            cancellationToken);

        if (exists)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Tên đăng nhập hoặc email đã tồn tại.",
                Status = StatusCodes.Status409Conflict
            });
        }

        var user = new AppUser
        {
            Username = normalizedUsername,
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            Role = request.Role,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        _db.AppUsers.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, AuthController.MapUser(user));
    }

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(typeof(UserSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateStatus(
        int id,
        [FromBody] UpdateUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        var currentUserIdRaw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(currentUserIdRaw, out var currentUserId) && currentUserId == id && !request.IsActive)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Bạn không thể tự khóa tài khoản của chính mình.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var user = await _db.AppUsers.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Không tìm thấy người dùng.",
                Status = StatusCodes.Status404NotFound
            });
        }

        user.IsActive = request.IsActive;
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(AuthController.MapUser(user));
    }
}
