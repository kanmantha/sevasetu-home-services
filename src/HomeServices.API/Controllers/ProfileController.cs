using HomeServices.Application.Interfaces;
using HomeServices.Domain.Entities;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.API.Controllers;

[ApiController]
[Route("api/v1")]
public class ProfileController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _current;
    public ProfileController(AppDbContext db, ICurrentUserService current) { _db = db; _current = current; }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<ApiResponse<UserProfileDto>>> Me()
    {
        var id = _current.UserId;
        if (id == null) return Unauthorized();
        var user = await _db.Users.Include(u => u.City).FirstOrDefaultAsync(u => u.Id == id);
        if (user == null) return NotFound();
        return Ok(ApiResponse<UserProfileDto>.Ok(new UserProfileDto(user.Id, user.FullName ?? "", user.Email, user.PhoneNumber, user.ProfilePhotoUrl, user.CityId, user.City?.Name)));
    }

    [Authorize]
    [HttpPut("me")]
    public async Task<ActionResult<ApiResponse<UserProfileDto>>> UpdateMe(UpdateProfileRequest req)
    {
        var id = _current.UserId;
        if (id == null) return Unauthorized();
        var user = await _db.Users.Include(u => u.City).FirstOrDefaultAsync(u => u.Id == id);
        if (user == null) return NotFound();
        user.FullName = req.FullName;
        if (!string.IsNullOrWhiteSpace(req.Email)) user.Email = req.Email;
        user.CityId = req.CityId;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<UserProfileDto>.Ok(new UserProfileDto(user.Id, user.FullName ?? "", user.Email, user.PhoneNumber, user.ProfilePhotoUrl, user.CityId, user.City?.Name), "Profile updated."));
    }

    [Authorize]
    [HttpGet("me/addresses")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<AddressDto>>>> MyAddresses()
    {
        var id = _current.UserId; if (id == null) return Unauthorized();
        var list = await _db.UserAddresses.Include(a => a.City).Include(a => a.Locality)
            .Where(a => a.UserId == id).OrderByDescending(a => a.IsDefault).ThenByDescending(a => a.CreatedAtUtc)
            .Select(a => new AddressDto(a.Id, a.Label, a.Line1, a.Line2, a.Landmark, a.CityId, a.City.Name, a.LocalityId, a.Locality != null ? a.Locality.Name : null, a.Pincode, a.Latitude, a.Longitude, a.IsDefault))
            .ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<AddressDto>>.Ok(list));
    }

    [Authorize]
    [HttpPost("me/addresses")]
    public async Task<ActionResult<ApiResponse<AddressDto>>> CreateAddress(UpsertAddressRequest req)
    {
        var id = _current.UserId; if (id == null) return Unauthorized();
        if (req.IsDefault)
        {
            var existing = await _db.UserAddresses.Where(a => a.UserId == id && a.IsDefault).ToListAsync();
            foreach (var e in existing) e.IsDefault = false;
        }
        var a = new UserAddress
        {
            UserId = id.Value, Label = req.Label, Line1 = req.Line1, Line2 = req.Line2, Landmark = req.Landmark,
            CityId = req.CityId, LocalityId = req.LocalityId, Pincode = req.Pincode,
            Latitude = req.Latitude, Longitude = req.Longitude, IsDefault = req.IsDefault
        };
        _db.UserAddresses.Add(a);
        await _db.SaveChangesAsync();
        var dto = await _db.UserAddresses.Include(x => x.City).Include(x => x.Locality)
            .Where(x => x.Id == a.Id)
            .Select(x => new AddressDto(x.Id, x.Label, x.Line1, x.Line2, x.Landmark, x.CityId, x.City.Name, x.LocalityId, x.Locality != null ? x.Locality.Name : null, x.Pincode, x.Latitude, x.Longitude, x.IsDefault))
            .FirstAsync();
        return Ok(ApiResponse<AddressDto>.Ok(dto, "Address saved."));
    }

    [Authorize]
    [HttpPut("me/addresses/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AddressDto>>> UpdateAddress(Guid id, UpsertAddressRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var a = await _db.UserAddresses.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId);
        if (a == null) return NotFound(ApiResponse<AddressDto>.Fail("Address not found."));
        if (req.IsDefault)
        {
            var others = await _db.UserAddresses.Where(x => x.UserId == userId && x.IsDefault && x.Id != id).ToListAsync();
            foreach (var e in others) e.IsDefault = false;
        }
        a.Label = req.Label; a.Line1 = req.Line1; a.Line2 = req.Line2; a.Landmark = req.Landmark;
        a.CityId = req.CityId; a.LocalityId = req.LocalityId; a.Pincode = req.Pincode;
        a.Latitude = req.Latitude; a.Longitude = req.Longitude; a.IsDefault = req.IsDefault;
        await _db.SaveChangesAsync();
        var dto = await _db.UserAddresses.Include(x => x.City).Include(x => x.Locality)
            .Where(x => x.Id == a.Id)
            .Select(x => new AddressDto(x.Id, x.Label, x.Line1, x.Line2, x.Landmark, x.CityId, x.City.Name, x.LocalityId, x.Locality != null ? x.Locality.Name : null, x.Pincode, x.Latitude, x.Longitude, x.IsDefault))
            .FirstAsync();
        return Ok(ApiResponse<AddressDto>.Ok(dto, "Address updated."));
    }

    [Authorize]
    [HttpDelete("me/addresses/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAddress(Guid id)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var a = await _db.UserAddresses.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId);
        if (a == null) return NotFound(ApiResponse<object>.Fail("Address not found."));

        var inUse = await _db.Bookings.AnyAsync(b => b.AddressId == id);
        if (inUse)
            return BadRequest(ApiResponse<object>.Fail("This address is linked to existing bookings and cannot be deleted. You can add a new address and set it as default instead."));

        _db.UserAddresses.Remove(a);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return BadRequest(ApiResponse<object>.Fail("This address cannot be deleted because it is in use."));
        }
        return Ok(ApiResponse<object>.Ok(new { deleted = true }, "Address removed."));
    }
}
