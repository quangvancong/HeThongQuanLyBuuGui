using System.Security.Cryptography;
using DuLieuChung.Contracts;
using DuLieuChung.Models;
using DuLieuChung.Services;
using Microsoft.EntityFrameworkCore;
using QuanLyBuuGui.Api.Data;
using QuanLyBuuGui.Api.DTOs;

namespace QuanLyBuuGui.Api.Services;

public enum ServiceErrorKind
{
    None,
    NotFound,
    Conflict,
    BadRequest
}

public sealed record ServiceResult<T>(
    T? Data,
    ServiceErrorKind ErrorKind = ServiceErrorKind.None,
    string? ErrorMessage = null)
{
    public bool IsSuccess => ErrorKind == ServiceErrorKind.None;
    public static ServiceResult<T> Ok(T data) => new(data);
    public static ServiceResult<T> NotFound(string message) => new(default, ServiceErrorKind.NotFound, message);
    public static ServiceResult<T> Conflict(string message) => new(default, ServiceErrorKind.Conflict, message);
    public static ServiceResult<T> BadRequest(string message) => new(default, ServiceErrorKind.BadRequest, message);
}

public interface IShipmentService
{
    Task<PagedResult<ShipmentSummaryResponse>> QueryAsync(ShipmentQueryParameters query, CancellationToken cancellationToken);
    Task<ShipmentDetailResponse?> GetByTrackingCodeAsync(string trackingCode, CancellationToken cancellationToken);
    Task<ServiceResult<ShipmentDetailResponse>> CreateAsync(CreateShipmentRequest request, string? actorUsername, CancellationToken cancellationToken);
    Task<ServiceResult<ShipmentDetailResponse>> UpdateAsync(string trackingCode, UpdateShipmentRequest request, CancellationToken cancellationToken);
    Task<ServiceResult<ShipmentDetailResponse>> AddEventAsync(string trackingCode, UpdateShipmentStatusRequest request, string? actorUsername, CancellationToken cancellationToken);
    Task<ServiceResult<ShipmentDetailResponse>> CancelAsync(string trackingCode, CancelShipmentRequest request, string? actorUsername, CancellationToken cancellationToken);
    Task<ServiceResult<bool>> DeleteAsync(string trackingCode, CancellationToken cancellationToken);
    Task<ShipmentStatsResponse> GetStatsAsync(CancellationToken cancellationToken);
}

public sealed class ShipmentService : IShipmentService
{
    private const int MaxTrackingRetries = 3;
    private const string TrackingAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly ApplicationDbContext _db;
    private readonly INotificationClient _notificationClient;

    public ShipmentService(ApplicationDbContext db, INotificationClient notificationClient)
    {
        _db = db;
        _notificationClient = notificationClient;
    }

    public async Task<PagedResult<ShipmentSummaryResponse>> QueryAsync(
        ShipmentQueryParameters query,
        CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        IQueryable<Shipment> q = _db.Shipments.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(s =>
                s.TrackingCode.Contains(term) ||
                s.SenderName.Contains(term) ||
                s.SenderPhone.Contains(term) ||
                s.ReceiverName.Contains(term) ||
                s.ReceiverPhone.Contains(term) ||
                s.DestinationAddress.Contains(term));
        }

        if (query.Status.HasValue)
        {
            q = q.Where(s => s.Status == query.Status.Value);
        }

        if (query.IsExpress.HasValue)
        {
            q = q.Where(s => s.IsExpress == query.IsExpress.Value);
        }

        if (query.FromDate.HasValue)
        {
            var fromUtc = DateTime.SpecifyKind(query.FromDate.Value.Date, DateTimeKind.Utc);
            q = q.Where(s => s.CreatedAt >= fromUtc);
        }

        if (query.ToDate.HasValue)
        {
            var toUtcExclusive = DateTime.SpecifyKind(query.ToDate.Value.Date.AddDays(1), DateTimeKind.Utc);
            q = q.Where(s => s.CreatedAt < toUtcExclusive);
        }

        var totalCount = await q.CountAsync(cancellationToken);

        var items = await q
            .OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new ShipmentSummaryResponse(
                s.Id,
                s.TrackingCode,
                s.SenderName,
                s.SenderPhone,
                s.ReceiverName,
                s.ReceiverPhone,
                s.OriginAddress,
                s.DestinationAddress,
                s.WeightKg,
                s.ShippingFee,
                s.IsExpress,
                s.Note,
                s.Status.ToString(),
                ShipmentStatusRules.GetDisplayName(s.Status),
                s.CreatedAt,
                s.UpdatedAt,
                s.DeliveredAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<ShipmentSummaryResponse>(items, totalCount, page, pageSize);
    }

    public async Task<ShipmentDetailResponse?> GetByTrackingCodeAsync(
        string trackingCode,
        CancellationToken cancellationToken)
    {
        var normalized = NormalizeTrackingCode(trackingCode);
        var shipment = await _db.Shipments
            .AsNoTracking()
            .Include(s => s.Events)
            .FirstOrDefaultAsync(s => s.TrackingCode == normalized, cancellationToken);

        return shipment is null ? null : MapDetail(shipment);
    }

    public async Task<ServiceResult<ShipmentDetailResponse>> CreateAsync(
        CreateShipmentRequest request,
        string? actorUsername,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var fee = ShippingFeeCalculator.Calculate(request.WeightKg, request.IsExpress);
        Shipment? shipment = null;

        for (var attempt = 1; attempt <= MaxTrackingRetries; attempt++)
        {
            var trackingCode = GenerateTrackingCode(now);
            shipment = new Shipment
            {
                TrackingCode = trackingCode,
                SenderName = request.SenderName.Trim(),
                SenderPhone = request.SenderPhone.Trim(),
                ReceiverName = request.ReceiverName.Trim(),
                ReceiverPhone = request.ReceiverPhone.Trim(),
                OriginAddress = request.OriginAddress.Trim(),
                DestinationAddress = request.DestinationAddress.Trim(),
                WeightKg = Math.Round(request.WeightKg, 2),
                ShippingFee = fee,
                IsExpress = request.IsExpress,
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
                Status = ShipmentStatus.Created,
                CreatedAt = now,
                UpdatedAt = now
            };

            shipment.Events.Add(new ShipmentEvent
            {
                Status = ShipmentStatus.Created,
                Location = request.OriginAddress.Trim(),
                Description = "Bưu gửi đã được tiếp nhận và tạo vận đơn.",
                CreatedBy = actorUsername,
                Timestamp = now
            });

            _db.Shipments.Add(shipment);

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
                break;
            }
            catch (DbUpdateException) when (attempt < MaxTrackingRetries)
            {
                _db.Entry(shipment).State = EntityState.Detached;
                shipment = null;
            }
        }

        if (shipment is null)
        {
            return ServiceResult<ShipmentDetailResponse>.Conflict("Không thể tạo mã vận đơn duy nhất, vui lòng thử lại.");
        }

        await _notificationClient.SendShipmentNotificationAsync(
            new SendNotificationRequest(
                TrackingCode: shipment.TrackingCode,
                RecipientName: shipment.ReceiverName,
                RecipientPhone: shipment.ReceiverPhone,
                Status: shipment.Status.ToString(),
                StatusDisplay: ShipmentStatusRules.GetDisplayName(shipment.Status),
                Location: shipment.OriginAddress,
                Message: $"Bưu gửi {shipment.TrackingCode} từ {shipment.SenderName} đã được tiếp nhận. Cước phí: {shipment.ShippingFee:N0}đ."),
            cancellationToken);

        return ServiceResult<ShipmentDetailResponse>.Ok(MapDetail(shipment));
    }

    public async Task<ServiceResult<ShipmentDetailResponse>> UpdateAsync(
        string trackingCode,
        UpdateShipmentRequest request,
        CancellationToken cancellationToken)
    {
        var normalized = NormalizeTrackingCode(trackingCode);
        var shipment = await _db.Shipments
            .Include(s => s.Events)
            .FirstOrDefaultAsync(s => s.TrackingCode == normalized, cancellationToken);

        if (shipment is null)
        {
            return ServiceResult<ShipmentDetailResponse>.NotFound($"Không tìm thấy bưu gửi với mã '{normalized}'.");
        }

        if (ShipmentStatusRules.IsTerminal(shipment.Status))
        {
            return ServiceResult<ShipmentDetailResponse>.Conflict(
                $"Không thể chỉnh sửa bưu gửi đang ở trạng thái kết thúc ({ShipmentStatusRules.GetDisplayName(shipment.Status)}).");
        }

        shipment.SenderName = request.SenderName.Trim();
        shipment.SenderPhone = request.SenderPhone.Trim();
        shipment.ReceiverName = request.ReceiverName.Trim();
        shipment.ReceiverPhone = request.ReceiverPhone.Trim();
        shipment.OriginAddress = request.OriginAddress.Trim();
        shipment.DestinationAddress = request.DestinationAddress.Trim();
        shipment.WeightKg = Math.Round(request.WeightKg, 2);
        shipment.IsExpress = request.IsExpress;
        shipment.ShippingFee = ShippingFeeCalculator.Calculate(shipment.WeightKg, shipment.IsExpress);
        shipment.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        shipment.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        return ServiceResult<ShipmentDetailResponse>.Ok(MapDetail(shipment));
    }

    public async Task<ServiceResult<ShipmentDetailResponse>> AddEventAsync(
        string trackingCode,
        UpdateShipmentStatusRequest request,
        string? actorUsername,
        CancellationToken cancellationToken)
    {
        var normalized = NormalizeTrackingCode(trackingCode);
        var shipment = await _db.Shipments
            .Include(s => s.Events)
            .FirstOrDefaultAsync(s => s.TrackingCode == normalized, cancellationToken);

        if (shipment is null)
        {
            return ServiceResult<ShipmentDetailResponse>.NotFound($"Không tìm thấy bưu gửi với mã '{normalized}'.");
        }

        if (shipment.Status != request.Status && !ShipmentStatusRules.CanTransition(shipment.Status, request.Status))
        {
            var allowed = ShipmentStatusRules.GetAllowedNextStatuses(shipment.Status);
            var allowedText = allowed.Count == 0
                ? "không có (trạng thái kết thúc)"
                : string.Join(", ", allowed.Select(ShipmentStatusRules.GetDisplayName));

            return ServiceResult<ShipmentDetailResponse>.Conflict(
                $"Không thể chuyển từ '{ShipmentStatusRules.GetDisplayName(shipment.Status)}' sang '{ShipmentStatusRules.GetDisplayName(request.Status)}'. Trạng thái hợp lệ tiếp theo: {allowedText}.");
        }

        var now = DateTime.UtcNow;
        shipment.Status = request.Status;
        shipment.UpdatedAt = now;
        if (request.Status == ShipmentStatus.Delivered && shipment.DeliveredAt is null)
        {
            shipment.DeliveredAt = now;
        }

        var evt = new ShipmentEvent
        {
            Status = request.Status,
            Location = request.Location.Trim(),
            Description = request.Description.Trim(),
            CreatedBy = actorUsername,
            Timestamp = now
        };

        shipment.Events.Add(evt);
        await _db.SaveChangesAsync(cancellationToken);

        await _notificationClient.SendShipmentNotificationAsync(
            new SendNotificationRequest(
                TrackingCode: shipment.TrackingCode,
                RecipientName: shipment.ReceiverName,
                RecipientPhone: shipment.ReceiverPhone,
                Status: shipment.Status.ToString(),
                StatusDisplay: ShipmentStatusRules.GetDisplayName(shipment.Status),
                Location: evt.Location,
                Message: $"[{ShipmentStatusRules.GetDisplayName(shipment.Status)}] {evt.Description} (tại {evt.Location})."),
            cancellationToken);

        return ServiceResult<ShipmentDetailResponse>.Ok(MapDetail(shipment));
    }

    public Task<ServiceResult<ShipmentDetailResponse>> CancelAsync(
        string trackingCode,
        CancelShipmentRequest request,
        string? actorUsername,
        CancellationToken cancellationToken)
    {
        return AddEventAsync(
            trackingCode,
            new UpdateShipmentStatusRequest
            {
                Status = ShipmentStatus.Cancelled,
                Location = string.IsNullOrWhiteSpace(request.Location) ? "Hệ thống quản lý" : request.Location.Trim(),
                Description = $"Hủy bưu gửi: {request.Reason.Trim()}"
            },
            actorUsername,
            cancellationToken);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(string trackingCode, CancellationToken cancellationToken)
    {
        var normalized = NormalizeTrackingCode(trackingCode);
        var shipment = await _db.Shipments
            .FirstOrDefaultAsync(s => s.TrackingCode == normalized, cancellationToken);

        if (shipment is null)
        {
            return ServiceResult<bool>.NotFound($"Không tìm thấy bưu gửi với mã '{normalized}'.");
        }

        _db.Shipments.Remove(shipment);
        await _db.SaveChangesAsync(cancellationToken);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ShipmentStatsResponse> GetStatsAsync(CancellationToken cancellationToken)
    {
        var statusGroups = await _db.Shipments
            .AsNoTracking()
            .GroupBy(s => s.Status)
            .Select(g => new { Status = g.Key, Count = g.Count(), Revenue = g.Sum(x => x.ShippingFee) })
            .ToListAsync(cancellationToken);

        var byStatus = Enum.GetValues<ShipmentStatus>()
            .ToDictionary(s => s.ToString(), _ => 0, StringComparer.OrdinalIgnoreCase);

        var total = 0;
        var delivered = 0;
        var failedOrReturned = 0;
        var cancelled = 0;
        var revenue = 0m;

        foreach (var group in statusGroups)
        {
            byStatus[group.Status.ToString()] = group.Count;
            total += group.Count;
            if (group.Status != ShipmentStatus.Cancelled)
            {
                revenue += group.Revenue;
            }

            switch (group.Status)
            {
                case ShipmentStatus.Delivered:
                    delivered += group.Count;
                    break;
                case ShipmentStatus.Failed:
                case ShipmentStatus.Returned:
                    failedOrReturned += group.Count;
                    break;
                case ShipmentStatus.Cancelled:
                    cancelled += group.Count;
                    break;
            }
        }

        var active = total - delivered - failedOrReturned - cancelled;

        return new ShipmentStatsResponse(
            TotalShipments: total,
            ActiveShipments: Math.Max(0, active),
            DeliveredShipments: delivered,
            FailedOrReturnedShipments: failedOrReturned,
            CancelledShipments: cancelled,
            TotalShippingRevenue: revenue,
            ByStatus: byStatus);
    }

    private static string NormalizeTrackingCode(string trackingCode) =>
        trackingCode.Trim().ToUpperInvariant();

    private static string GenerateTrackingCode(DateTime utcNow)
    {
        Span<char> suffix = stackalloc char[6];
        for (var i = 0; i < suffix.Length; i++)
        {
            suffix[i] = TrackingAlphabet[RandomNumberGenerator.GetInt32(TrackingAlphabet.Length)];
        }

        return $"BG{utcNow:yyMMdd}{new string(suffix)}";
    }

    private static ShipmentDetailResponse MapDetail(Shipment s) =>
        new(
            Id: s.Id,
            TrackingCode: s.TrackingCode,
            SenderName: s.SenderName,
            SenderPhone: s.SenderPhone,
            ReceiverName: s.ReceiverName,
            ReceiverPhone: s.ReceiverPhone,
            OriginAddress: s.OriginAddress,
            DestinationAddress: s.DestinationAddress,
            WeightKg: s.WeightKg,
            ShippingFee: s.ShippingFee,
            IsExpress: s.IsExpress,
            Note: s.Note,
            Status: s.Status.ToString(),
            StatusDisplay: ShipmentStatusRules.GetDisplayName(s.Status),
            IsTerminal: ShipmentStatusRules.IsTerminal(s.Status),
            AllowedNextStatuses: ShipmentStatusRules.GetAllowedNextStatuses(s.Status)
                .Select(x => x.ToString())
                .ToList(),
            CreatedAt: s.CreatedAt,
            UpdatedAt: s.UpdatedAt,
            DeliveredAt: s.DeliveredAt,
            Events: s.Events
                .OrderByDescending(e => e.Timestamp)
                .ThenByDescending(e => e.Id)
                .Select(e => new ShipmentEventResponse(
                    e.Id,
                    e.Status.ToString(),
                    ShipmentStatusRules.GetDisplayName(e.Status),
                    e.Location,
                    e.Description,
                    e.CreatedBy,
                    e.Timestamp))
                .ToList());
}
