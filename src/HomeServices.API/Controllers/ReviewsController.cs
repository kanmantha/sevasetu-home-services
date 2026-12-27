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
[Route("api/v1/reviews")]
public class ReviewsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _current;
    public ReviewsController(AppDbContext db, ICurrentUserService current) { _db = db; _current = current; }

    [Authorize(Roles = "Customer")]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<ReviewDto>>> Create(CreateReviewRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        if (req.Rating < 1 || req.Rating > 5) return BadRequest(ApiResponse<ReviewDto>.Fail("Rating must be between 1 and 5."));
        var booking = await _db.Bookings.Include(b => b.Assignments).ThenInclude(a => a.ProfessionalProfile)
            .FirstOrDefaultAsync(b => b.Id == req.BookingId && b.CustomerUserId == userId.Value);
        if (booking == null) return NotFound(ApiResponse<ReviewDto>.Fail("Booking not found."));
        if (booking.Status != BookingStatus.JobCompleted && booking.Status != BookingStatus.PaymentCompleted && booking.Status != BookingStatus.Closed)
            return BadRequest(ApiResponse<ReviewDto>.Fail("You can review only after the job is completed."));
        if (await _db.Reviews.AnyAsync(r => r.BookingId == booking.Id)) return BadRequest(ApiResponse<ReviewDto>.Fail("Booking already reviewed."));

        var pro = booking.Assignments.OrderByDescending(a => a.AssignedAtUtc).FirstOrDefault(a => a.IsActive)?.ProfessionalProfile;
        if (pro == null) return BadRequest(ApiResponse<ReviewDto>.Fail("No professional assigned to this booking."));

        var review = new Review
        {
            BookingId = booking.Id, CustomerUserId = userId.Value, ProfessionalProfileId = pro.Id,
            Rating = req.Rating, Comment = req.Comment, IsVisible = true
        };
        _db.Reviews.Add(review);
        await _db.SaveChangesAsync();

        var stats = await _db.Reviews.Where(r => r.ProfessionalProfileId == pro.Id && r.IsVisible)
            .GroupBy(r => r.ProfessionalProfileId)
            .Select(g => new { Count = g.Count(), Avg = g.Average(r => (decimal)r.Rating) }).FirstAsync();
        pro.ReviewCount = stats.Count;
        pro.AverageRating = Math.Round(stats.Avg, 2);
        await _db.SaveChangesAsync();

        return Ok(ApiResponse<ReviewDto>.Ok(new ReviewDto(review.Id, review.BookingId, pro.Id, null, review.Rating, review.Comment, _current.Email ?? "Customer", review.CreatedAtUtc, true), "Review submitted."));
    }

    [HttpGet("professional/{profileId:guid}")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ReviewDto>>>> ByProfessional(Guid profileId)
    {
        var list = await _db.Reviews.Include(r => r.CustomerUser).Include(r => r.ProfessionalProfile).ThenInclude(p => p.User)
            .Where(r => r.ProfessionalProfileId == profileId && r.IsVisible).OrderByDescending(r => r.CreatedAtUtc).Take(50)
            .Select(r => new ReviewDto(r.Id, r.BookingId, r.ProfessionalProfileId, r.ProfessionalProfile.User.FullName, r.Rating, r.Comment, r.CustomerUser.FullName ?? "Customer", r.CreatedAtUtc, r.IsVisible))
            .ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<ReviewDto>>.Ok(list));
    }

    [Authorize]
    [HttpGet("mine")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ReviewDto>>>> Mine()
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var list = await _db.Reviews.Include(r => r.CustomerUser).Include(r => r.ProfessionalProfile).ThenInclude(p => p.User)
            .Where(r => r.CustomerUserId == userId.Value).OrderByDescending(r => r.CreatedAtUtc).Take(50)
            .Select(r => new ReviewDto(r.Id, r.BookingId, r.ProfessionalProfileId, r.ProfessionalProfile.User.FullName, r.Rating, r.Comment, r.CustomerUser.FullName ?? "Customer", r.CreatedAtUtc, r.IsVisible))
            .ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<ReviewDto>>.Ok(list));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}/visibility")]
    public async Task<ActionResult<ApiResponse<object>>> SetVisibility(Guid id, [FromBody] bool visible)
    {
        var r = await _db.Reviews.FindAsync(id);
        if (r == null) return NotFound(ApiResponse<object>.Fail("Review not found."));
        r.IsVisible = visible; r.IsModerated = true;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { visible }, "Review updated."));
    }
}
