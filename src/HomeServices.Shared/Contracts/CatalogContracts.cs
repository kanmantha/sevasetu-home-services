namespace HomeServices.Shared.Contracts;

public record CityDto(Guid Id, string Name, string Slug, string StateName, bool IsActive);
public record LocalityDto(Guid Id, string Name, string Slug, Guid CityId, string? Pincode, bool IsServiceable);
public record CategoryDto(Guid Id, string Name, string Slug, string? Description, string? IconUrl, string? ImageUrl, int DisplayOrder, Guid? ParentCategoryId);
public record ServiceDto(Guid Id, string Name, string Slug, string? Summary, string? Description, decimal BasePrice, int DurationMinutes, string? ImageUrl, Guid CategoryId, string CategoryName, bool IsFeatured);
public record ServicePackageDto(Guid Id, string Name, string? Description, decimal Price, int DurationMinutes);
public record ServiceDetailDto(ServiceDto Service, IReadOnlyList<ServicePackageDto> Packages, IReadOnlyList<string> Images);

public record CreateCategoryRequest(string Name, string Slug, string? Description, string? IconUrl, string? ImageUrl, int DisplayOrder, Guid? ParentCategoryId, bool IsActive)
{
    public string Name { get; set; } = Name;
    public string Slug { get; set; } = Slug;
    public string? Description { get; set; } = Description;
    public string? IconUrl { get; set; } = IconUrl;
    public string? ImageUrl { get; set; } = ImageUrl;
    public int DisplayOrder { get; set; } = DisplayOrder;
    public Guid? ParentCategoryId { get; set; } = ParentCategoryId;
    public bool IsActive { get; set; } = IsActive;
}
public record CreateServiceRequest(Guid CategoryId, string Name, string Slug, string? Summary, string? Description, decimal BasePrice, int DurationMinutes, decimal? PlatformCommissionPercent, decimal? TaxPercent, bool IsActive, bool IsFeatured, string? ImageUrl)
{
    public Guid CategoryId { get; set; } = CategoryId;
    public string Name { get; set; } = Name;
    public string Slug { get; set; } = Slug;
    public string? Summary { get; set; } = Summary;
    public string? Description { get; set; } = Description;
    public decimal BasePrice { get; set; } = BasePrice;
    public int DurationMinutes { get; set; } = DurationMinutes;
    public decimal? PlatformCommissionPercent { get; set; } = PlatformCommissionPercent;
    public decimal? TaxPercent { get; set; } = TaxPercent;
    public bool IsActive { get; set; } = IsActive;
    public bool IsFeatured { get; set; } = IsFeatured;
    public string? ImageUrl { get; set; } = ImageUrl;
}
public record CreateCityRequest(string Name, string Slug, Guid StateId, bool IsActive)
{
    public string Name { get; set; } = Name;
    public string Slug { get; set; } = Slug;
    public Guid StateId { get; set; } = StateId;
    public bool IsActive { get; set; } = IsActive;
}
public record CreateLocalityRequest(string Name, string Slug, Guid CityId, string? Pincode, decimal? Latitude, decimal? Longitude, bool IsServiceable)
{
    public string Name { get; set; } = Name;
    public string Slug { get; set; } = Slug;
    public Guid CityId { get; set; } = CityId;
    public string? Pincode { get; set; } = Pincode;
    public decimal? Latitude { get; set; } = Latitude;
    public decimal? Longitude { get; set; } = Longitude;
    public bool IsServiceable { get; set; } = IsServiceable;
}
