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
[Route("api/v1/professionals")]
public class ProfessionalsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _current;
    public ProfessionalsController(AppDbContext db, ICurrentUserService current) { _db = db; _current = current; }

    [HttpGet("available")]
    public async Task<ActionResult<ApiResponse<object>>> Available([FromQuery] Guid cityId, [FromQuery] Guid? localityId, [FromQuery] Guid serviceId, [FromQuery] DateOnly date, [FromQuery] TimeOnly start)
    {
        var service = await _db.Services.FindAsync(serviceId);
        if (service == null) return NotFound(ApiResponse<object>.Fail("Service not found."));
        var end = start.AddMinutes(service.DurationMinutes);

        var pros = await _db.ProfessionalProfiles
            .Include(p => p.User)
            .Include(p => p.ServiceAreas)
            .Include(p => p.Skills)
            .Include(p => p.Availabilities)
            .Where(p => p.IsApproved && !p.IsSuspended && p.AvailabilityStatus != ProfessionalAvailabilityStatus.Offline)
            .Where(p => p.Skills.Any(s => s.ServiceId == serviceId || s.ServiceCategoryId == service.CategoryId))
            .Where(p => p.ServiceAreas.Any(a => a.CityId == cityId && (localityId == null || a.LocalityId == null || a.LocalityId == localityId)))
            .ToListAsync();

        var day = date.DayOfWeek;
        var available = new List<object>();
        foreach (var p in pros)
        {
            var hasSchedule = p.Availabilities.Any(a => a.DayOfWeek == day && a.IsAvailable && a.StartTime <= start && a.EndTime >= end);
            if (!hasSchedule) continue;
            var conflict = await _db.BookingAssignments
                .Where(a => a.ProfessionalProfileId == p.Id && a.IsActive)
                .Select(a => a.Booking)
                .AnyAsync(b => b.ScheduledDate == date
                    && b.Status != BookingStatus.Cancelled && b.Status != BookingStatus.Rejected && b.Status != BookingStatus.Closed
                    && start < b.ScheduledEndTime && end > b.ScheduledStartTime);
            if (conflict) continue;
            available.Add(new { professionalProfileId = p.Id, name = p.User.FullName, rating = p.AverageRating, reviewCount = p.ReviewCount, experienceYears = p.ExperienceYears });
        }

        return Ok(ApiResponse<object>.Ok(new { serviceAreaSupported = pros.Count > 0, availableCount = available.Count, professionals = available }));
    }

    [Authorize(Roles = "Professional")]
    [HttpGet("me/dashboard")]
    public async Task<ActionResult<ApiResponse<object>>> MyDashboard()
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var pro = await _db.ProfessionalProfiles
            .Include(p => p.Availabilities)
            .Include(p => p.ServiceAreas).ThenInclude(sa => sa.City)
            .Include(p => p.ServiceAreas).ThenInclude(sa => sa.Locality)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.UserId == userId);
        if (pro == null) return NotFound(ApiResponse<object>.Fail("Professional profile not found."));

        var myBookingIds = await _db.BookingAssignments.Where(a => a.ProfessionalProfileId == pro.Id && a.IsActive).Select(a => a.BookingId).ToListAsync();
        var totalJobs = await _db.Bookings.CountAsync(b => myBookingIds.Contains(b.Id));
        var completed = await _db.Bookings.CountAsync(b => myBookingIds.Contains(b.Id) && (b.Status == BookingStatus.JobCompleted || b.Status == BookingStatus.PaymentCompleted || b.Status == BookingStatus.Closed));
        var upcoming = await _db.Bookings.CountAsync(b => myBookingIds.Contains(b.Id) && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.ProfessionalAssigned || b.Status == BookingStatus.ProfessionalOnTheWay || b.Status == BookingStatus.Arrived || b.Status == BookingStatus.JobStarted));
        var earnings = await _db.Bookings.Where(b => myBookingIds.Contains(b.Id) && (b.Status == BookingStatus.JobCompleted || b.Status == BookingStatus.PaymentCompleted || b.Status == BookingStatus.Closed)).SumAsync(b => (decimal?)b.ProfessionalEarningAmount) ?? 0;

        var recent = await _db.Bookings.Include(b => b.City).Include(b => b.Items).ThenInclude(i => i.Service)
            .Where(b => myBookingIds.Contains(b.Id)).OrderByDescending(b => b.ScheduledDate).ThenByDescending(b => b.ScheduledStartTime).Take(10)
            .Select(b => new BookingSummaryDto(b.Id, b.BookingNumber, b.Status.ToString(), b.ScheduledDate, b.ScheduledStartTime, b.TotalAmount, b.Currency, b.Items.Select(i => i.Service.Name).FirstOrDefault(), b.City.Name, b.ProfessionalEarningAmount))
            .ToListAsync();

        var availabilities = pro.Availabilities.OrderBy(a => a.DayOfWeek)
            .Select(a => new { dayOfWeek = a.DayOfWeek.ToString(), startTime = a.StartTime.ToString("HH:mm"), endTime = a.EndTime.ToString("HH:mm"), isAvailable = a.IsAvailable }).ToList();
        var serviceAreas = pro.ServiceAreas.OrderBy(sa => sa.City.Name).ThenBy(sa => sa.Locality != null ? sa.Locality.Name : "")
            .Select(sa => new { id = sa.Id, cityId = sa.CityId, cityName = sa.City != null ? sa.City.Name : "", localityId = sa.LocalityId, localityName = sa.Locality != null ? sa.Locality.Name : null, pincode = sa.Pincode }).ToList();

        return Ok(ApiResponse<object>.Ok(new
        {
            profile = new
            {
                pro.Id, pro.IsApproved, pro.IsSuspended,
                kycStatus = pro.KycStatus.ToString(),
                policeVerificationStatus = pro.PoliceVerificationStatus.ToString(),
                availabilityStatus = pro.AvailabilityStatus.ToString(),
                pro.AverageRating, pro.ReviewCount, pro.ExperienceYears, pro.Bio, pro.ServiceRadiusKm
            },
            stats = new { totalJobs, completed, upcoming, earnings },
            recentJobs = recent,
            availabilities,
            serviceAreas
        }));
    }

    [Authorize(Roles = "Professional")]
    [HttpGet("me/availability")]
    public async Task<ActionResult<ApiResponse<object>>> GetAvailability()
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var pro = await _db.ProfessionalProfiles.Include(p => p.Availabilities).FirstOrDefaultAsync(p => p.UserId == userId);
        if (pro == null) return NotFound(ApiResponse<object>.Fail("Professional profile not found."));
        var slots = pro.Availabilities.OrderBy(a => a.DayOfWeek)
            .Select(a => new { dayOfWeek = a.DayOfWeek.ToString(), startTime = a.StartTime.ToString("HH:mm"), endTime = a.EndTime.ToString("HH:mm"), isAvailable = a.IsAvailable }).ToList();
        return Ok(ApiResponse<object>.Ok(new { status = pro.AvailabilityStatus.ToString(), slots }));
    }

    [Authorize(Roles = "Professional")]
    [HttpPut("me/availability")]
    public async Task<ActionResult<ApiResponse<object>>> SetAvailability([FromBody] AvailabilityUpdateRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var pro = await _db.ProfessionalProfiles.Include(p => p.Availabilities).FirstOrDefaultAsync(p => p.UserId == userId);
        if (pro == null) return NotFound(ApiResponse<object>.Fail("Professional profile not found."));

        var statusText = string.Equals(req.Status, "Available", StringComparison.OrdinalIgnoreCase) ? "Online" : req.Status;
        if (!Enum.TryParse<ProfessionalAvailabilityStatus>(statusText, true, out var st))
            return BadRequest(ApiResponse<object>.Fail("Status must be Online, Busy or Offline."));
        pro.AvailabilityStatus = st;

        var parsedSlots = new List<(DayOfWeek Day, TimeOnly Start, TimeOnly End, bool IsAvailable)>();
        foreach (var s in req.Slots)
        {
            if (!Enum.TryParse<DayOfWeek>(s.DayOfWeek, true, out var day))
                return BadRequest(ApiResponse<object>.Fail($"Invalid day of week: {s.DayOfWeek}"));
            if (s.IsAvailable && s.StartTime >= s.EndTime)
                return BadRequest(ApiResponse<object>.Fail($"Start time must be before end time for {day}."));
            if (!parsedSlots.Any(p => p.Day == day))
                parsedSlots.Add((day, s.StartTime, s.EndTime, s.IsAvailable));
        }

        _db.ProfessionalAvailabilities.RemoveRange(pro.Availabilities);
        foreach (var s in parsedSlots)
            _db.ProfessionalAvailabilities.Add(new ProfessionalAvailability { ProfessionalProfileId = pro.Id, DayOfWeek = s.Day, StartTime = s.Start, EndTime = s.End, IsAvailable = s.IsAvailable });

        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { updated = true, status = pro.AvailabilityStatus.ToString() }, "Availability saved."));
    }

    [Authorize(Roles = "Professional")]
    [HttpGet("me/service-areas")]
    public async Task<ActionResult<ApiResponse<object>>> GetServiceAreas()
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var pro = await _db.ProfessionalProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        if (pro == null) return NotFound(ApiResponse<object>.Fail("Professional profile not found."));
        var list = await _db.ProfessionalServiceAreas.Include(sa => sa.City).Include(sa => sa.Locality)
            .Where(sa => sa.ProfessionalProfileId == pro.Id)
            .OrderBy(sa => sa.City.Name).ThenBy(sa => sa.Locality != null ? sa.Locality.Name : "")
            .Select(sa => new { id = sa.Id, cityId = sa.CityId, cityName = sa.City != null ? sa.City.Name : "", localityId = sa.LocalityId, localityName = sa.Locality != null ? sa.Locality.Name : null, pincode = sa.Pincode })
            .ToListAsync();
        return Ok(ApiResponse<object>.Ok(list));
    }

    [Authorize(Roles = "Professional")]
    [HttpPost("me/service-areas")]
    public async Task<ActionResult<ApiResponse<object>>> AddServiceArea([FromBody] ServiceAreaRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var pro = await _db.ProfessionalProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        if (pro == null) return NotFound(ApiResponse<object>.Fail("Professional profile not found."));
        if (!await _db.Cities.AnyAsync(c => c.Id == req.CityId && c.IsActive))
            return BadRequest(ApiResponse<object>.Fail("Please select a valid city."));
        if (req.LocalityId.HasValue && !await _db.Localities.AnyAsync(l => l.Id == req.LocalityId.Value && l.CityId == req.CityId))
            return BadRequest(ApiResponse<object>.Fail("The selected locality does not belong to that city."));

        var pincode = string.IsNullOrWhiteSpace(req.Pincode) ? null : req.Pincode.Trim();
        if (pincode != null && (pincode.Length != 6 || !pincode.All(char.IsDigit)))
            return BadRequest(ApiResponse<object>.Fail("Pincode must be 6 digits (or leave blank)."));

        var duplicate = await _db.ProfessionalServiceAreas.AnyAsync(sa =>
            sa.ProfessionalProfileId == pro.Id && sa.CityId == req.CityId && sa.LocalityId == req.LocalityId &&
            (sa.Pincode == pincode || (sa.Pincode == null && pincode == null)));
        if (duplicate)
            return BadRequest(ApiResponse<object>.Fail("This service area is already in your list."));

        var area = new ProfessionalServiceArea { ProfessionalProfileId = pro.Id, CityId = req.CityId, LocalityId = req.LocalityId, Pincode = pincode };
        _db.ProfessionalServiceAreas.Add(area);
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { id = area.Id, added = true }, "Service area added."));
    }

    [Authorize(Roles = "Professional")]
    [HttpDelete("me/service-areas/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteServiceArea(Guid id)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var pro = await _db.ProfessionalProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        if (pro == null) return NotFound(ApiResponse<object>.Fail("Professional profile not found."));
        var area = await _db.ProfessionalServiceAreas.FirstOrDefaultAsync(sa => sa.Id == id && sa.ProfessionalProfileId == pro.Id);
        if (area == null) return NotFound(ApiResponse<object>.Fail("Service area not found."));
        _db.ProfessionalServiceAreas.Remove(area);
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { removed = true }, "Service area removed."));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<ApiResponse<object>>> Approve(Guid id)
    {
        var pro = await _db.ProfessionalProfiles.FindAsync(id);
        if (pro == null) return NotFound(ApiResponse<object>.Fail("Not found."));
        pro.IsApproved = true; pro.KycStatus = DocumentVerificationStatus.Approved;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { approved = true }));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/suspend")]
    public async Task<ActionResult<ApiResponse<object>>> Suspend(Guid id)
    {
        var pro = await _db.ProfessionalProfiles.FindAsync(id);
        if (pro == null) return NotFound(ApiResponse<object>.Fail("Not found."));
        pro.IsSuspended = true; pro.IsApproved = false;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { suspended = true }));
    }

    public record AvailabilitySlotInput(string DayOfWeek, TimeOnly StartTime, TimeOnly EndTime, bool IsAvailable);
    public record AvailabilityUpdateRequest(string Status, List<AvailabilitySlotInput> Slots);
    public record ServiceAreaRequest(Guid CityId, Guid? LocalityId, string? Pincode);
}
