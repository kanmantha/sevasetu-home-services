using System;
using System.Collections.Generic;
using HomeServices.Domain.Common;

namespace HomeServices.Domain.Entities;

public class ServiceCategory : BaseEntity
{
    public string Name { get; set; } = default!;
    public string Slug { get; set; } = default!;
    public string? Description { get; set; }
    public string? IconUrl { get; set; }
    public string? ImageUrl { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid? ParentCategoryId { get; set; }
    public ServiceCategory? ParentCategory { get; set; }
    public ICollection<ServiceCategory> SubCategories { get; set; } = new List<ServiceCategory>();
    public ICollection<Service> Services { get; set; } = new List<Service>();
}

public class Service : BaseEntity
{
    public Guid CategoryId { get; set; }
    public ServiceCategory Category { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string Slug { get; set; } = default!;
    public string? Description { get; set; }
    public string? Summary { get; set; }
    public decimal BasePrice { get; set; }
    public int DurationMinutes { get; set; }
    public decimal? PlatformCommissionPercent { get; set; } // override
    public decimal? TaxPercent { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsFeatured { get; set; }
    public int DisplayOrder { get; set; }
    public string? ImageUrl { get; set; }

    public ICollection<ServicePackage> Packages { get; set; } = new List<ServicePackage>();
    public ICollection<ServiceImage> Images { get; set; } = new List<ServiceImage>();
    public ICollection<BookingItem> BookingItems { get; set; } = new List<BookingItem>();
}

public class ServicePackage : BaseEntity
{
    public Guid ServiceId { get; set; }
    public Service Service { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int DurationMinutes { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ServiceImage : BaseEntity
{
    public Guid ServiceId { get; set; }
    public Service Service { get; set; } = default!;
    public string Url { get; set; } = default!;
    public bool IsPrimary { get; set; }
    public int DisplayOrder { get; set; }
}
