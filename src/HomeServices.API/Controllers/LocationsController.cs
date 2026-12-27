using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.API.Controllers;

[ApiController]
[Route("api/v1/locations")]
public class LocationsController : ControllerBase
{
    private readonly AppDbContext _db;
    public LocationsController(AppDbContext db) { _db = db; }

    [HttpGet("states")]
    public async Task<ActionResult<ApiResponse<object>>> States()
    {
        var states = await _db.States.OrderBy(s => s.Name)
            .Select(s => new { s.Id, s.Name, s.Code }).ToListAsync();
        return Ok(ApiResponse<object>.Ok(states));
    }

    [HttpGet("cities")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CityDto>>>> Cities()
    {
        var cities = await _db.Cities.Include(c => c.State).Where(c => c.IsActive).OrderBy(c => c.Name)
            .Select(c => new CityDto(c.Id, c.Name, c.Slug, c.State.Name, c.IsActive)).ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<CityDto>>.Ok(cities));
    }

    [HttpGet("cities/{cityId:guid}/localities")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LocalityDto>>>> Localities(Guid cityId)
    {
        var list = await _db.Localities.Where(l => l.CityId == cityId && l.IsServiceable).OrderBy(l => l.Name)
            .Select(l => new LocalityDto(l.Id, l.Name, l.Slug, l.CityId, l.Pincode, l.IsServiceable)).ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<LocalityDto>>.Ok(list));
    }
}
