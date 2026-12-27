using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.API.Controllers;

[ApiController]
[Route("api/v1/catalog")]
public class CatalogController : ControllerBase
{
    private readonly AppDbContext _db;
    public CatalogController(AppDbContext db) { _db = db; }

    [HttpGet("categories")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CategoryDto>>>> Categories([FromQuery] Guid? parentId = null)
    {
        var q = _db.ServiceCategories.Where(c => c.IsActive);
        q = parentId.HasValue ? q.Where(c => c.ParentCategoryId == parentId) : q.Where(c => c.ParentCategoryId == null);
        var list = await q.OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Slug, c.Description, c.IconUrl, c.ImageUrl, c.DisplayOrder, c.ParentCategoryId))
            .ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<CategoryDto>>.Ok(list));
    }

    [HttpGet("categories/{slug}/services")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ServiceDto>>>> ServicesByCategory(string slug, [FromQuery] Guid? cityId = null)
    {
        var cat = await _db.ServiceCategories.FirstOrDefaultAsync(c => c.Slug == slug);
        if (cat == null) return NotFound(ApiResponse<IReadOnlyList<ServiceDto>>.Fail("Category not found."));
        var list = await _db.Services.Where(s => s.CategoryId == cat.Id && s.IsActive)
            .OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name)
            .Select(s => new ServiceDto(s.Id, s.Name, s.Slug, s.Summary, s.Description, s.BasePrice, s.DurationMinutes, s.ImageUrl, s.CategoryId, cat.Name, s.IsFeatured))
            .ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<ServiceDto>>.Ok(list));
    }

    [HttpGet("services")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ServiceDto>>>> Search([FromQuery] string? q, [FromQuery] Guid? categoryId, [FromQuery] bool? featured)
    {
        var query = _db.Services.Include(s => s.Category).Where(s => s.IsActive);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.ToLower();
            query = query.Where(s => s.Name.ToLower().Contains(term) || (s.Summary ?? "").ToLower().Contains(term));
        }
        if (categoryId.HasValue) query = query.Where(s => s.CategoryId == categoryId);
        if (featured == true) query = query.Where(s => s.IsFeatured);

        var list = await query.OrderByDescending(s => s.IsFeatured).ThenBy(s => s.Name).Take(50)
            .Select(s => new ServiceDto(s.Id, s.Name, s.Slug, s.Summary, s.Description, s.BasePrice, s.DurationMinutes, s.ImageUrl, s.CategoryId, s.Category.Name, s.IsFeatured))
            .ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<ServiceDto>>.Ok(list));
    }

    [HttpGet("services/{slug}")]
    public async Task<ActionResult<ApiResponse<ServiceDetailDto>>> ServiceDetail(string slug)
    {
        var s = await _db.Services.Include(x => x.Category).Include(x => x.Packages).Include(x => x.Images)
            .FirstOrDefaultAsync(x => x.Slug == slug && x.IsActive);
        if (s == null) return NotFound(ApiResponse<ServiceDetailDto>.Fail("Service not found."));
        var dto = new ServiceDetailDto(
            new ServiceDto(s.Id, s.Name, s.Slug, s.Summary, s.Description, s.BasePrice, s.DurationMinutes, s.ImageUrl, s.CategoryId, s.Category.Name, s.IsFeatured),
            s.Packages.Where(p => p.IsActive).Select(p => new ServicePackageDto(p.Id, p.Name, p.Description, p.Price, p.DurationMinutes)).ToList(),
            s.Images.OrderBy(i => i.DisplayOrder).Select(i => i.Url).DefaultIfEmpty(s.ImageUrl ?? "").Where(x => !string.IsNullOrEmpty(x)).ToList()
        );
        return Ok(ApiResponse<ServiceDetailDto>.Ok(dto));
    }
}
