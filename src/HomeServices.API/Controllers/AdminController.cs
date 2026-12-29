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
[Route("api/v1/admin")]
[Authorize(Roles = "Admin,Support")]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly INotificationService _notifications;
    public AdminController(AppDbContext db, INotificationService notifications) { _db = db; _notifications = notifications; }

    [HttpGet("dashboard")]
    public async Task<ActionResult<ApiResponse<object>>> Dashboard()
    {
        var totalCustomers = await _db.CustomerProfiles.CountAsync();
        var totalPros = await _db.ProfessionalProfiles.CountAsync();
        var activePros = await _db.ProfessionalProfiles.CountAsync(p => p.IsApproved && !p.IsSuspended);
        var totalBookings = await _db.Bookings.CountAsync();
        var completed = await _db.Bookings.CountAsync(b => b.Status == BookingStatus.JobCompleted || b.Status == BookingStatus.PaymentCompleted || b.Status == BookingStatus.Closed);
        var cancelled = await _db.Bookings.CountAsync(b => b.Status == BookingStatus.Cancelled);
        var revenue = await _db.Bookings.Where(b => b.Status == BookingStatus.PaymentCompleted || b.Status == BookingStatus.Closed || b.Status == BookingStatus.JobCompleted).SumAsync(b => (decimal?)b.TotalAmount) ?? 0;
        var commission = await _db.Bookings.Where(b => b.Status == BookingStatus.PaymentCompleted || b.Status == BookingStatus.Closed || b.Status == BookingStatus.JobCompleted).SumAsync(b => (decimal?)b.PlatformCommissionAmount) ?? 0;

        var recent = await _db.Bookings.Include(b => b.City).Include(b => b.Items).ThenInclude(i => i.Service)
            .OrderByDescending(b => b.CreatedAtUtc).Take(10)
            .Select(b => new BookingSummaryDto(b.Id, b.BookingNumber, b.Status.ToString(), b.ScheduledDate, b.ScheduledStartTime, b.TotalAmount, b.Currency, b.Items.Select(i => i.Service.Name).FirstOrDefault(), b.City.Name))
            .ToListAsync();

        return Ok(ApiResponse<object>.Ok(new {
            totalCustomers, totalProfessionals = totalPros, activeProfessionals = activePros,
            totalBookings, completedBookings = completed, cancelledBookings = cancelled,
            grossBookingValue = revenue, platformRevenue = commission,
            recentBookings = recent
        }));
    }

    [HttpGet("bookings")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<BookingSummaryDto>>>> Bookings([FromQuery] string? status)
    {
        var q = _db.Bookings.Include(b => b.City).Include(b => b.Items).ThenInclude(i => i.Service).AsQueryable();
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<BookingStatus>(status, true, out var st)) q = q.Where(b => b.Status == st);
        var list = await q.OrderByDescending(b => b.CreatedAtUtc).Take(200)
            .Select(b => new BookingSummaryDto(b.Id, b.BookingNumber, b.Status.ToString(), b.ScheduledDate, b.ScheduledStartTime, b.TotalAmount, b.Currency, b.Items.Select(i => i.Service.Name).FirstOrDefault(), b.City.Name))
            .ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<BookingSummaryDto>>.Ok(list));
    }

    [HttpPost("bookings/{bookingId:guid}/assign")]
    public async Task<ActionResult<ApiResponse<object>>> Assign(Guid bookingId, AssignProfessionalRequest req)
    {
        var booking = await _db.Bookings.Include(b => b.StatusHistory).Include(b => b.Assignments).FirstOrDefaultAsync(b => b.Id == bookingId);
        if (booking == null) return NotFound(ApiResponse<object>.Fail("Booking not found."));
        var pro = await _db.ProfessionalProfiles.FindAsync(req.ProfessionalProfileId);
        if (pro == null || !pro.IsApproved || pro.IsSuspended) return BadRequest(ApiResponse<object>.Fail("Professional not available."));

        // prevent double-assign overlap
        var conflict = await _db.BookingAssignments.Where(a => a.ProfessionalProfileId == pro.Id && a.IsActive)
            .Select(a => a.Booking).AnyAsync(b => b.Id != bookingId && b.ScheduledDate == booking.ScheduledDate
                && b.Status != BookingStatus.Cancelled && b.Status != BookingStatus.Rejected && b.Status != BookingStatus.Closed
                && booking.ScheduledStartTime < b.ScheduledEndTime && booking.ScheduledEndTime > b.ScheduledStartTime);
        if (conflict) return BadRequest(ApiResponse<object>.Fail("Professional has a conflicting booking."));

        foreach (var a in booking.Assignments.Where(a => a.IsActive)) { a.IsActive = false; }
        _db.BookingAssignments.Add(new BookingAssignment { BookingId = bookingId, ProfessionalProfileId = pro.Id, IsActive = true, AssignedAtUtc = DateTime.UtcNow });
        var from = booking.Status;
        booking.Status = BookingStatus.ProfessionalAssigned;
        _db.BookingStatusHistories.Add(new BookingStatusHistory { BookingId = bookingId, FromStatus = from, ToStatus = BookingStatus.ProfessionalAssigned, Notes = "Assigned by admin", ChangedAtUtc = DateTime.UtcNow });
        await _db.SaveChangesAsync();
        await _notifications.NotifyUserAsync(pro.UserId, "New job assigned", $"Booking {booking.BookingNumber} on {booking.ScheduledDate:dd MMM} at {booking.ScheduledStartTime:HH:mm} has been assigned to you.", "Job", "Booking", bookingId);
        await _notifications.NotifyUserAsync(booking.CustomerUserId, "Professional assigned", $"A professional has been assigned to booking {booking.BookingNumber}.", "Booking", "Booking", bookingId);
        return Ok(ApiResponse<object>.Ok(new { assigned = true }, "Professional assigned."));
    }

    [HttpGet("professionals")]
    public async Task<ActionResult<ApiResponse<object>>> Professionals([FromQuery] string? status)
    {
        var q = _db.ProfessionalProfiles.Include(p => p.User).Include(p => p.HomeCity).AsQueryable();
        if (status == "pending") q = q.Where(p => !p.IsApproved && !p.IsSuspended);
        if (status == "approved") q = q.Where(p => p.IsApproved);
        if (status == "suspended") q = q.Where(p => p.IsSuspended);
        var list = await q.OrderByDescending(p => p.CreatedAtUtc).Take(200)
            .Select(p => new { p.Id, p.User.FullName, p.User.Email, p.User.PhoneNumber, City = p.HomeCity != null ? p.HomeCity.Name : null, p.IsApproved, p.IsSuspended, KycStatus = p.KycStatus.ToString(), p.AverageRating, p.ReviewCount })
            .ToListAsync();
        return Ok(ApiResponse<object>.Ok(list));
    }

    [HttpGet("customers")]
    public async Task<ActionResult<ApiResponse<object>>> Customers()
    {
        var list = await _db.CustomerProfiles.Include(c => c.User).ThenInclude(u => u!.City)
            .OrderByDescending(c => c.CreatedAtUtc).Take(200)
            .Select(c => new { c.Id, c.User.FullName, c.User.Email, c.User.PhoneNumber, City = c.User.City != null ? c.User.City.Name : null, c.User.CreatedAtUtc, c.User.IsActive })
            .ToListAsync();
        return Ok(ApiResponse<object>.Ok(list));
    }

    [HttpGet("categories")]
    public async Task<ActionResult<ApiResponse<object>>> Categories() =>
        Ok(ApiResponse<object>.Ok(await _db.ServiceCategories.OrderBy(c => c.DisplayOrder).Select(c => new { c.Id, c.Name, c.Slug, c.IsActive, c.ParentCategoryId }).ToListAsync()));

    [HttpPost("categories")]
    public async Task<ActionResult<ApiResponse<object>>> CreateCategory(CreateCategoryRequest req)
    {
        var cat = new ServiceCategory { Name = req.Name, Slug = req.Slug, Description = req.Description, IconUrl = req.IconUrl, ImageUrl = req.ImageUrl, DisplayOrder = req.DisplayOrder, ParentCategoryId = req.ParentCategoryId, IsActive = req.IsActive };
        _db.ServiceCategories.Add(cat); await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { cat.Id }, "Category created."));
    }

    [HttpPost("services")]
    public async Task<ActionResult<ApiResponse<object>>> CreateService(CreateServiceRequest req)
    {
        var svc = new Service { CategoryId = req.CategoryId, Name = req.Name, Slug = req.Slug, Summary = req.Summary, Description = req.Description, BasePrice = req.BasePrice, DurationMinutes = req.DurationMinutes, PlatformCommissionPercent = req.PlatformCommissionPercent, TaxPercent = req.TaxPercent, IsActive = req.IsActive, IsFeatured = req.IsFeatured, ImageUrl = req.ImageUrl };
        _db.Services.Add(svc); await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { svc.Id }, "Service created."));
    }

    [HttpPost("cities")]
    public async Task<ActionResult<ApiResponse<object>>> CreateCity(CreateCityRequest req)
    {
        var city = new City { Name = req.Name, Slug = req.Slug, StateId = req.StateId, IsActive = req.IsActive };
        _db.Cities.Add(city); await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { city.Id }, "City created."));
    }

    [HttpPost("localities")]
    public async Task<ActionResult<ApiResponse<object>>> CreateLocality(CreateLocalityRequest req)
    {
        var loc = new Locality { Name = req.Name, Slug = req.Slug, CityId = req.CityId, Pincode = req.Pincode, Latitude = req.Latitude, Longitude = req.Longitude, IsServiceable = req.IsServiceable };
        _db.Localities.Add(loc); await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { loc.Id }, "Locality created."));
    }

    [HttpGet("coupons")]
    public async Task<ActionResult<ApiResponse<object>>> Coupons() =>
        Ok(ApiResponse<object>.Ok(await _db.Coupons.OrderByDescending(c => c.CreatedAtUtc).Select(c => new { c.Id, c.Code, c.Description, c.DiscountPercent, c.MaxDiscountAmount, c.MinOrderAmount, c.ValidFromUtc, c.ValidToUtc, c.IsActive }).ToListAsync()));

    [HttpPost("coupons")]
    public async Task<ActionResult<ApiResponse<object>>> CreateCoupon([FromBody] Coupon req)
    {
        req.Code = req.Code.ToUpper().Trim();
        _db.Coupons.Add(req); await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { req.Id }, "Coupon created."));
    }
}
