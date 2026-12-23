namespace DuLieuChung.Contracts;

public sealed record SendNotificationRequest(
    string TrackingCode,
    string RecipientName,
    string RecipientPhone,
    string Status,
    string StatusDisplay,
    string Location,
    string Message,
    string Channel = "SMS",
    string? RecipientEmail = null);

public sealed record NotificationRecord(
    Guid Id,
    string TrackingCode,
    string RecipientName,
    string RecipientPhone,
    string Status,
    string StatusDisplay,
    string Location,
    string Message,
    string Channel,
    string DeliveryState,
    DateTime CreatedAt);

public sealed record NotificationSendResponse(
    bool Accepted,
    NotificationRecord Notification);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);
}
