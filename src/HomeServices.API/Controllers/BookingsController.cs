using HomeServices.Application.Interfaces;
using HomeServices.Domain.Entities;
using HomeServices.Domain.Enums;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Infrastructure.Services;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.API.Controllers;

[ApiController]
[Route("api/v1/bookings")]
public class BookingsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _current;
    private readonly BookingService _bookingService;
    private readonly INotificationService _notifications;
    public BookingsController(AppDbContext db, ICurrentUserService current, BookingService bookingService, INotificationService notifications)
    { _db = db; _current = current; _bookingService = bookingService; _notifications = notifications; }

    [Authorize]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<BookingSummaryDto>>> Create(CreateBookingRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var (ok, error, booking) = await _bookingService.CreateBookingAsync(userId.Value, req);
        if (!ok || booking == null) return BadRequest(ApiResponse<BookingSummaryDto>.Fail(error ?? "Could not create booking."));

        // load names
        var b = await _db.Bookings.Include(x => x.City).Include(x => x.Items).ThenInclude(i => i.Service)
            .FirstAsync(x => x.Id == booking.Id);
        await _notifications.NotifyUserAsync(b.CustomerUserId, "Booking requested", $"Your booking {b.BookingNumber} was created for {b.ScheduledDate:dd MMM} at {b.ScheduledStartTime:HH:mm}.", "Booking", "Booking", b.Id);
        var dto = new BookingSummaryDto(b.Id, b.BookingNumber, b.Status.ToString(), b.ScheduledDate, b.ScheduledStartTime, b.TotalAmount, b.Currency, b.Items.FirstOrDefault()?.Service.Name, b.City.Name);
        return Ok(ApiResponse<BookingSummaryDto>.Ok(dto, "Booking created."));
    }

    [Authorize]
    [HttpGet("my")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<BookingSummaryDto>>>> MyBookings()
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var role = _current.Role;
        IQueryable<Booking> q = _db.Bookings.Include(b => b.City).Include(b => b.Items).ThenInclude(i => i.Service);
        if (role == "Professional")
        {
            var pro = await _db.ProfessionalProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (pro == null) return Ok(ApiResponse<IReadOnlyList<BookingSummaryDto>>.Ok(Array.Empty<BookingSummaryDto>()));
            q = q.Where(b => b.Assignments.Any(a => a.ProfessionalProfileId == pro.Id && a.IsActive));
        }
        else
        {
            q = q.Where(b => b.CustomerUserId == userId);
        }

        var isProRole = role == "Professional";
        var list = await q.OrderByDescending(b => b.CreatedAtUtc).Take(100)
            .Select(b => new BookingSummaryDto(b.Id, b.BookingNumber, b.Status.ToString(), b.ScheduledDate, b.ScheduledStartTime, b.TotalAmount, b.Currency, b.Items.Select(i => i.Service.Name).FirstOrDefault(), b.City.Name, isProRole ? b.ProfessionalEarningAmount : null))
            .ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<BookingSummaryDto>>.Ok(list));
    }

    [Authorize]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<BookingDetailDto>>> Get(Guid id)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var b = await _db.Bookings
            .Include(x => x.Address).ThenInclude(a => a.City)
            .Include(x => x.Address).ThenInclude(a => a.Locality)
            .Include(x => x.City).Include(x => x.Locality)
            .Include(x => x.CustomerUser)
            .Include(x => x.Items).ThenInclude(i => i.Service)
            .Include(x => x.Items).ThenInclude(i => i.ServicePackage)
            .Include(x => x.StatusHistory)
            .Include(x => x.Assignments).ThenInclude(a => a.ProfessionalProfile).ThenInclude(p => p.User)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (b == null) return NotFound(ApiResponse<BookingDetailDto>.Fail("Booking not found."));

        var isOwner = b.CustomerUserId == userId;
        var isAdmin = _current.Role is "Admin" or "Support";
        var isAssignedPro = false;
        if (_current.Role == "Professional")
        {
            var pro = await _db.ProfessionalProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            isAssignedPro = pro != null && b.Assignments.Any(a => a.ProfessionalProfileId == pro.Id);
        }
        if (!isOwner && !isAdmin && !isAssignedPro) return Forbid();

        var dto = MapDetail(b);
        return Ok(ApiResponse<BookingDetailDto>.Ok(dto));
    }

    [Authorize]
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<object>>> Cancel(Guid id, [FromBody] UpdateBookingStatusRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var b = await _db.Bookings.Include(x => x.StatusHistory).FirstOrDefaultAsync(x => x.Id == id);
        if (b == null) return NotFound(ApiResponse<object>.Fail("Booking not found."));
        if (b.CustomerUserId != userId && _current.Role != "Admin") return Forbid();
        if (b.Status is BookingStatus.JobCompleted or BookingStatus.Closed or BookingStatus.Cancelled)
            return BadRequest(ApiResponse<object>.Fail("Booking cannot be cancelled in its current state."));

        var from = b.Status;
        b.Status = BookingStatus.Cancelled;
        b.CancellationReason = req.Notes;
        _db.BookingStatusHistories.Add(new BookingStatusHistory { BookingId = b.Id, FromStatus = from, ToStatus = BookingStatus.Cancelled, Notes = req.Notes, ChangedByUserId = userId, ChangedAtUtc = DateTime.UtcNow });
        await _db.SaveChangesAsync();
        await _notifications.NotifyUserAsync(b.CustomerUserId, "Booking cancelled", $"Booking {b.BookingNumber} was cancelled.", "Booking", "Booking", b.Id);
        return Ok(ApiResponse<object>.Ok(new { cancelled = true }, "Booking cancelled."));
    }

    [Authorize(Roles = "Admin,Professional")]
    [HttpPost("{id:guid}/status")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateStatus(Guid id, UpdateBookingStatusRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        if (!Enum.TryParse<BookingStatus>(req.Status, true, out var to)) return BadRequest(ApiResponse<object>.Fail("Invalid status."));
        var b = await _db.Bookings.Include(x => x.StatusHistory).Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == id);
        if (b == null) return NotFound(ApiResponse<object>.Fail("Booking not found."));

        if (_current.Role == "Professional")
        {
            var pro = await _db.ProfessionalProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (pro == null || !b.Assignments.Any(a => a.ProfessionalProfileId == pro.Id && a.IsActive)) return Forbid();
            // professionals can only move forward through allowed statuses
            var allowed = new[] { BookingStatus.ProfessionalOnTheWay, BookingStatus.Arrived, BookingStatus.JobStarted, BookingStatus.JobCompleted };
            if (!allowed.Contains(to)) return BadRequest(ApiResponse<object>.Fail("Professionals cannot set this status."));
            if (b.Status is BookingStatus.JobCompleted or BookingStatus.PaymentCompleted or BookingStatus.Closed or BookingStatus.Cancelled or BookingStatus.Rejected)
                return BadRequest(ApiResponse<object>.Fail("This job is already finished and cannot change status."));
            if ((int)to <= (int)b.Status)
                return BadRequest(ApiResponse<object>.Fail("Job status can only move forward."));
        }

        var from = b.Status;
        b.Status = to;
        _db.BookingStatusHistories.Add(new BookingStatusHistory { BookingId = b.Id, FromStatus = from, ToStatus = to, Notes = req.Notes, ChangedByUserId = userId, ChangedAtUtc = DateTime.UtcNow });
        await _db.SaveChangesAsync();
        await _notifications.NotifyUserAsync(b.CustomerUserId, "Booking update", $"Booking {b.BookingNumber}: {FriendlyStatus(to)}", "Booking", "Booking", b.Id);
        return Ok(ApiResponse<object>.Ok(new { status = b.Status.ToString() }, "Status updated."));
    }

    private static string FriendlyStatus(BookingStatus status) => status switch
    {
        BookingStatus.Pending => "Pending confirmation",
        BookingStatus.Confirmed => "Confirmed",
        BookingStatus.ProfessionalAssigned => "Professional assigned",
        BookingStatus.ProfessionalOnTheWay => "Professional is on the way",
        BookingStatus.Arrived => "Professional has arrived",
        BookingStatus.JobStarted => "Job in progress",
        BookingStatus.JobCompleted => "Job marked completed",
        BookingStatus.PaymentCompleted => "Payment completed",
        BookingStatus.Closed => "Closed",
        BookingStatus.Cancelled => "Cancelled",
        BookingStatus.Rejected => "Rejected",
        _ => status.ToString()
    };

    private static BookingDetailDto MapDetail(Booking b)
    {
        var activeAssignment = b.Assignments.OrderByDescending(a => a.AssignedAtUtc).FirstOrDefault(a => a.IsActive);
        return new BookingDetailDto(
            b.Id, b.BookingNumber, b.Status.ToString(), b.ScheduledDate, b.ScheduledStartTime, b.ScheduledEndTime,
            $"{b.Address.Line1}, {b.Address.Line2}".Trim().TrimEnd(','), b.City.Name, b.Locality?.Name,
            b.SubTotal, b.TaxAmount, b.DiscountAmount, b.TotalAmount, b.PlatformCommissionAmount, b.ProfessionalEarningAmount, b.Currency,
            b.CustomerUser.FullName, activeAssignment?.ProfessionalProfile.User.FullName,
            b.Items.Select(i => new BookingLineDto(i.Service.Name, i.ServicePackage?.Name, i.Quantity, i.UnitPrice, i.LineTotal)).ToList(),
            b.StatusHistory.OrderBy(h => h.ChangedAtUtc).Select(h => new BookingStatusDto(h.FromStatus.ToString(), h.ToStatus.ToString(), h.Notes, h.ChangedAtUtc, h.ChangedByUserId?.ToString())).ToList()
        );
    }
}
