using HomeServices.Application.Interfaces;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.API.Controllers;

[ApiController]
[Route("api/v1/coupons")]
public class CouponsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _current;
    public CouponsController(AppDbContext db, ICurrentUserService current) { _db = db; _current = current; }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<object>>> Active()
    {
        var now = DateTime.UtcNow;
        var list = await _db.Coupons.Where(c => c.IsActive && c.ValidFromUtc <= now && c.ValidToUtc >= now)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Select(c => new { c.Code, c.Description, c.DiscountPercent, c.MaxDiscountAmount, c.MinOrderAmount })
            .ToListAsync();
        return Ok(ApiResponse<object>.Ok(list));
    }

    [Authorize]
    [HttpPost("validate")]
    public async Task<ActionResult<ApiResponse<CouponValidationDto>>> Validate(ValidateCouponRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var c = await _db.Coupons.FirstOrDefaultAsync(x => x.Code == req.CouponCode.Trim().ToUpper() && x.IsActive);
        if (c == null) return Ok(ApiResponse<CouponValidationDto>.Ok(new CouponValidationDto(false, "Invalid coupon code.", 0, null)));
        var now = DateTime.UtcNow;
        if (now < c.ValidFromUtc || now > c.ValidToUtc)
            return Ok(ApiResponse<CouponValidationDto>.Ok(new CouponValidationDto(false, "Coupon expired or not started.", 0, c.Code)));
        if (c.CityId.HasValue && req.CityId.HasValue && c.CityId != req.CityId)
            return Ok(ApiResponse<CouponValidationDto>.Ok(new CouponValidationDto(false, "Coupon is not valid in this city.", 0, c.Code)));
        if (c.MinOrderAmount.HasValue && req.OrderAmount < c.MinOrderAmount.Value)
            return Ok(ApiResponse<CouponValidationDto>.Ok(new CouponValidationDto(false, $"Minimum order amount is ₹{c.MinOrderAmount}.", 0, c.Code)));
        if (c.MaxUsageCount.HasValue && await _db.CouponUsages.CountAsync(u => u.CouponId == c.Id) >= c.MaxUsageCount.Value)
            return Ok(ApiResponse<CouponValidationDto>.Ok(new CouponValidationDto(false, "Coupon usage limit reached.", 0, c.Code)));
        if (c.MaxUsagePerUser.HasValue && await _db.CouponUsages.CountAsync(u => u.CouponId == c.Id && u.UserId == userId) >= c.MaxUsagePerUser.Value)
            return Ok(ApiResponse<CouponValidationDto>.Ok(new CouponValidationDto(false, "You have already used this coupon.", 0, c.Code)));

        var discount = Math.Round(req.OrderAmount * c.DiscountPercent / 100m, 2);
        if (c.MaxDiscountAmount.HasValue) discount = Math.Min(discount, c.MaxDiscountAmount.Value);
        return Ok(ApiResponse<CouponValidationDto>.Ok(new CouponValidationDto(true, "Coupon applied.", discount, c.Code)));
    }
}
