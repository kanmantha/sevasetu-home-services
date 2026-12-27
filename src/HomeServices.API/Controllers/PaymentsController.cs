using HomeServices.Application.Interfaces;
using HomeServices.Domain.Enums;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.API.Controllers;

[ApiController]
[Route("api/v1/payments")]
public class PaymentsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPaymentGateway _gateway;
    private readonly ICurrentUserService _current;
    private readonly IConfiguration _config;
    public PaymentsController(AppDbContext db, IPaymentGateway gateway, ICurrentUserService current, IConfiguration config)
    { _db = db; _gateway = gateway; _current = current; _config = config; }

    [Authorize]
    [HttpPost("create-order/{bookingId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> CreateOrder(Guid bookingId)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var booking = await _db.Bookings.Include(b => b.Payment).FirstOrDefaultAsync(b => b.Id == bookingId && b.CustomerUserId == userId);
        if (booking == null) return NotFound(ApiResponse<object>.Fail("Booking not found."));
        if (booking.Payment == null) return BadRequest(ApiResponse<object>.Fail("Payment record missing."));

        var order = await _gateway.CreateOrderAsync(booking.Id, booking.TotalAmount, booking.Currency, booking.BookingNumber);
        booking.Payment.ProviderOrderId = order.OrderId;
        booking.Payment.Status = PaymentStatus.Pending;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { orderId = order.OrderId, amount = order.Amount, currency = order.Currency, keyId = order.KeyId, isMock = order.IsMock, bookingNumber = booking.BookingNumber }));
    }

    public record VerifyPaymentRequest(string OrderId, string PaymentId, string Signature);

    [Authorize]
    [HttpPost("verify/{bookingId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Verify(Guid bookingId, VerifyPaymentRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var booking = await _db.Bookings.Include(b => b.Payment)
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.CustomerUserId == userId);
        if (booking?.Payment == null) return NotFound(ApiResponse<object>.Fail("Booking/payment not found."));
        if (booking.Payment.Status == PaymentStatus.Captured)
            return Ok(ApiResponse<object>.Ok(new { already = true }, "Payment already verified."));

        if (booking.Payment.ProviderOrderId != req.OrderId)
            return BadRequest(ApiResponse<object>.Fail("Order mismatch."));

        var ok = _gateway.VerifySignature(req.OrderId, req.PaymentId, req.Signature);
        if (!ok)
        {
            booking.Payment.Status = PaymentStatus.Failed;
            booking.Payment.FailureReason = "Signature verification failed";
            await _db.SaveChangesAsync();
            return BadRequest(ApiResponse<object>.Fail("Payment verification failed."));
        }

        booking.Payment.Status = PaymentStatus.Captured;
        booking.Payment.ProviderPaymentId = req.PaymentId;
        booking.Payment.ProviderSignature = req.Signature;
        booking.Payment.PaidAtUtc = DateTime.UtcNow;
        var from = booking.Status;
        if (booking.Status == BookingStatus.Pending) booking.Status = BookingStatus.Confirmed;
        _db.BookingStatusHistories.Add(new Domain.Entities.BookingStatusHistory
        {
            BookingId = booking.Id, FromStatus = from, ToStatus = booking.Status,
            Notes = "Payment captured", ChangedByUserId = userId, ChangedAtUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { verified = true, status = booking.Status.ToString() }, "Payment verified."));
    }

    [HttpPost("webhook/razorpay")]
    [AllowAnonymous]
    public async Task<IActionResult> Webhook()
    {
        // Read body for signature validation. In mock/test mode we accept and log.
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync();
        var signature = Request.Headers["X-Razorpay-Signature"].FirstOrDefault();
        var secret = _config["Razorpay:WebhookSecret"];
        var enabled = _config.GetValue<bool>("Razorpay:Enabled");

        if (enabled)
        {
            if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signature))
                return BadRequest(new { success = false, message = "Missing webhook signature." });
            using var hmac = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes(secret));
            var hash = BitConverter.ToString(hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(body))).Replace("-", "").ToLowerInvariant();
            if (!string.Equals(hash, signature, StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { success = false, message = "Invalid webhook signature." });
        }

        // Minimal safe handler: acknowledge. Real order/payment reconciliation should be added
        // when Razorpay live keys are configured (parse event payload, idempotently update payment/booking).
        return Ok(new { received = true, mode = enabled ? "live" : "mock" });
    }
}
