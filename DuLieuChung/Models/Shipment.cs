namespace DuLieuChung.Models;

public class Shipment
{
    public int Id { get; set; }

    public string TrackingCode { get; set; } = string.Empty;

    public string SenderName { get; set; } = string.Empty;

    public string SenderPhone { get; set; } = string.Empty;

    public string ReceiverName { get; set; } = string.Empty;

    public string ReceiverPhone { get; set; } = string.Empty;

    public string OriginAddress { get; set; } = string.Empty;

    public string DestinationAddress { get; set; } = string.Empty;

    public decimal WeightKg { get; set; } = 0.5m;

    public decimal ShippingFee { get; set; }

    public bool IsExpress { get; set; }

    public string? Note { get; set; }

    public ShipmentStatus Status { get; set; } = ShipmentStatus.Created;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? DeliveredAt { get; set; }

    public ICollection<ShipmentEvent> Events { get; set; } = new List<ShipmentEvent>();
}
