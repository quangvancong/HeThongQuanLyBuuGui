
using DuLieuChung.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBuuGui.Api.Data;
using QuanLyBuuGui.Api.DTOs;

namespace QuanLyBuuGui.Api.Controllers;

[ApiController]
[Route("shipments")]
public class ShipmentsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public ShipmentsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // POST /shipments
    [HttpPost]
    public async Task<IActionResult> CreateShipment(
        [FromBody] CreateShipmentRequest request,
        CancellationToken cancellationToken)
    {
        var shipment = new Shipment
        {
            TrackingCode = $"BG{Guid.NewGuid():N}".ToUpperInvariant()[..14],
            SenderName = request.SenderName.Trim(),
            ReceiverName = request.ReceiverName.Trim(),
            ReceiverPhone = request.ReceiverPhone.Trim(),
            OriginAddress = request.OriginAddress.Trim(),
            DestinationAddress = request.DestinationAddress.Trim(),
            Status = ShipmentStatus.Created,
            CreatedAt = DateTime.UtcNow
        };

        var initialEvent = new ShipmentEvent
        {
            Status = ShipmentStatus.Created,
            Location = request.OriginAddress.Trim(),
            Description = "Bưu gửi đã được tạo.",
            Timestamp = DateTime.UtcNow
        };

        shipment.Events.Add(initialEvent);

        _context.Shipments.Add(shipment);

        await _context.SaveChangesAsync(cancellationToken);

        return Created(
            $"/shipments/{shipment.TrackingCode}",
            new
            {
                message = "Tạo bưu gửi thành công.",
                trackingCode = shipment.TrackingCode,
                senderName = shipment.SenderName,
                receiverName = shipment.ReceiverName,
                receiverPhone = shipment.ReceiverPhone,
                originAddress = shipment.OriginAddress,
                destinationAddress = shipment.DestinationAddress,
                status = shipment.Status.ToString(),
                createdAt = shipment.CreatedAt
            });
    }
}
