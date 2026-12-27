using HomeServices.Application.Interfaces;
using HomeServices.Domain.Entities;
using HomeServices.Domain.Enums;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.API.Controllers;

[ApiController]
[Route("api/v1/refunds")]
public class RefundsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _current;
    private readonly INotificationService _notifications;
    public RefundsController(AppDbContext db, ICurrentUserService current, INotificationService notifications)
    { _db = db; _current = current; _notifications = notifications; }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<RefundDto>>> Create(CreateRefundRequest req)
    {
        var booking = await _db.Bookings.Include(b => b.Payment).Include(b => b.StatusHistory)
            .Include(b => b.CustomerUser)
            .FirstOrDefaultAsync(b => b.Id == req.BookingId);
        if (booking == null) return NotFound(ApiResponse<RefundDto>.Fail("Booking not found."));
        if (booking.Payment == null) return BadRequest(ApiResponse<RefundDto>.Fail("No payment found for this booking."));
        if (booking.Payment.Method == PaymentMethod.Cash) return BadRequest(ApiResponse<RefundDto>.Fail("Cash bookings do not have online refunds."));

        var already = await _db.Refunds.Where(r => r.BookingId == booking.Id && r.Status != "Failed").SumAsync(r => (decimal?)r.Amount) ?? 0m;
        var remaining = booking.Payment.Amount - already;
        if (req.Amount <= 0 || req.Amount > remaining)
            return BadRequest(ApiResponse<RefundDto>.Fail($"Refund amount must be between ₹0.01 and ₹{remaining}."));

        var refund = new Refund
        {
            BookingId = booking.Id, PaymentId = booking.Payment.Id, Amount = req.Amount,
            Reason = req.Reason, Status = "Processed", ProcessedAtUtc = DateTime.UtcNow
        };
        _db.Refunds.Add(refund);
        booking.Payment.Status = req.Amount >= remaining ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
        var from = booking.Status;
        booking.Status = req.Amount >= remaining ? BookingStatus.Refunded : BookingStatus.RefundPending;
        _db.BookingStatusHistories.Add(new BookingStatusHistory
        {
            BookingId = booking.Id, FromStatus = from, ToStatus = booking.Status,
            Notes = $"Refund of ₹{req.Amount}: {req.Reason}", ChangedAtUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await _notifications.NotifyUserAsync(booking.CustomerUserId, "Refund processed", $"A refund of ₹{req.Amount} has been processed for {booking.BookingNumber}.", "Refund", "Booking", booking.Id);
        return Ok(ApiResponse<RefundDto>.Ok(new RefundDto(refund.Id, refund.BookingId, refund.Amount, refund.Status, refund.Reason, refund.ProcessedAtUtc), "Refund processed."));
    }

    [Authorize]
    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RefundDto>>>> List()
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var q = _db.Refunds.Include(r => r.Booking).AsQueryable();
        if (_current.Role != "Admin" && _current.Role != "Support") q = q.Where(r => r.Booking.CustomerUserId == userId);
        var list = await q.OrderByDescending(r => r.CreatedAtUtc).Take(100)
            .Select(r => new RefundDto(r.Id, r.BookingId, r.Amount, r.Status, r.Reason, r.ProcessedAtUtc)).ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<RefundDto>>.Ok(list));
    }
}
