namespace DuLieuChung.Models;

public enum ShipmentStatus
{
    Created = 0,
    PickedUp = 1,
    InTransit = 2,
    AtHub = 3,
    OutForDelivery = 4,
    Delivered = 5,
    Failed = 6,
    Returned = 7,
    Cancelled = 8
}

public static class ShipmentStatusRules
{
    private static readonly IReadOnlyDictionary<ShipmentStatus, ShipmentStatus[]> AllowedTransitions =
        new Dictionary<ShipmentStatus, ShipmentStatus[]>
        {
            [ShipmentStatus.Created] =
            [
                ShipmentStatus.PickedUp,
                ShipmentStatus.InTransit,
                ShipmentStatus.AtHub,
                ShipmentStatus.Cancelled
            ],
            [ShipmentStatus.PickedUp] =
            [
                ShipmentStatus.InTransit,
                ShipmentStatus.AtHub,
                ShipmentStatus.Cancelled
            ],
            [ShipmentStatus.InTransit] =
            [
                ShipmentStatus.AtHub,
                ShipmentStatus.OutForDelivery,
                ShipmentStatus.Failed,
                ShipmentStatus.Returned
            ],
            [ShipmentStatus.AtHub] =
            [
                ShipmentStatus.InTransit,
                ShipmentStatus.OutForDelivery,
                ShipmentStatus.Failed,
                ShipmentStatus.Returned,
                ShipmentStatus.Cancelled
            ],
            [ShipmentStatus.OutForDelivery] =
            [
                ShipmentStatus.Delivered,
                ShipmentStatus.Failed,
                ShipmentStatus.AtHub,
                ShipmentStatus.Returned
            ],
            [ShipmentStatus.Failed] =
            [
                ShipmentStatus.AtHub,
                ShipmentStatus.OutForDelivery,
                ShipmentStatus.Returned,
                ShipmentStatus.Cancelled
            ],
            [ShipmentStatus.Delivered] = [],
            [ShipmentStatus.Returned] = [],
            [ShipmentStatus.Cancelled] = []
        };

    public static bool CanTransition(ShipmentStatus from, ShipmentStatus to) =>
        AllowedTransitions.TryGetValue(from, out var nextStates) && nextStates.Contains(to);

    public static IReadOnlyList<ShipmentStatus> GetAllowedNextStatuses(ShipmentStatus current) =>
        AllowedTransitions.TryGetValue(current, out var nextStates) ? nextStates : [];

    public static bool IsTerminal(ShipmentStatus status) =>
        status is ShipmentStatus.Delivered or ShipmentStatus.Returned or ShipmentStatus.Cancelled;

    public static string GetDisplayName(ShipmentStatus status) => status switch
    {
        ShipmentStatus.Created => "Đã tiếp nhận",
        ShipmentStatus.PickedUp => "Đã lấy hàng",
        ShipmentStatus.InTransit => "Đang vận chuyển",
        ShipmentStatus.AtHub => "Tại bưu cục",
        ShipmentStatus.OutForDelivery => "Đang giao hàng",
        ShipmentStatus.Delivered => "Giao thành công",
        ShipmentStatus.Failed => "Giao thất bại",
        ShipmentStatus.Returned => "Đã hoàn hàng",
        ShipmentStatus.Cancelled => "Đã hủy",
        _ => status.ToString()
    };
}
