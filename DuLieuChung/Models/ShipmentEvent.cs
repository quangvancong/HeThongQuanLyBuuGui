namespace DuLieuChung.Models;

public class ShipmentEvent
{
    public int Id { get; set; }

    public int ShipmentId { get; set; }

    public Shipment Shipment { get; set; } = null!;

    public ShipmentStatus Status { get; set; }

    public string Location { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string? CreatedBy { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
