using HomeServices.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeServices.Infrastructure.Persistence.Configurations;

public class CoreConfig :
    IEntityTypeConfiguration<State>,
    IEntityTypeConfiguration<City>,
    IEntityTypeConfiguration<Locality>,
    IEntityTypeConfiguration<Pincode>,
    IEntityTypeConfiguration<UserAddress>,
    IEntityTypeConfiguration<ServiceCategory>,
    IEntityTypeConfiguration<Service>,
    IEntityTypeConfiguration<ServicePackage>,
    IEntityTypeConfiguration<ServiceImage>,
    IEntityTypeConfiguration<ApplicationSetting>,
    IEntityTypeConfiguration<CmsPage>,
    IEntityTypeConfiguration<Banner>
{
    public void Configure(EntityTypeBuilder<State> b)
    {
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Code).HasMaxLength(10).IsRequired();
        b.HasIndex(x => x.Code).IsUnique();
    }

    public void Configure(EntityTypeBuilder<City> b)
    {
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(120).IsRequired();
        b.HasIndex(x => x.Slug).IsUnique();
        b.HasIndex(x => new { x.StateId, x.Name }).IsUnique();
        b.Property(x => x.Latitude).HasPrecision(9, 6);
        b.Property(x => x.Longitude).HasPrecision(9, 6);
        b.HasOne(x => x.State).WithMany(s => s.Cities).HasForeignKey(x => x.StateId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<Locality> b)
    {
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(140).IsRequired();
        b.Property(x => x.Pincode).HasMaxLength(10);
        b.Property(x => x.Latitude).HasPrecision(9, 6);
        b.Property(x => x.Longitude).HasPrecision(9, 6);
        b.HasIndex(x => new { x.CityId, x.Slug }).IsUnique();
        b.HasIndex(x => x.Pincode);
        b.HasOne(x => x.City).WithMany(c => c.Localities).HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<Pincode> b)
    {
        b.Property(x => x.Code).HasMaxLength(10).IsRequired();
        b.HasIndex(x => new { x.Code, x.CityId }).IsUnique();
        b.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Locality).WithMany().HasForeignKey(x => x.LocalityId).OnDelete(DeleteBehavior.SetNull);
    }

    public void Configure(EntityTypeBuilder<UserAddress> b)
    {
        b.Property(x => x.Label).HasMaxLength(50).IsRequired();
        b.Property(x => x.Line1).HasMaxLength(200).IsRequired();
        b.Property(x => x.Line2).HasMaxLength(200);
        b.Property(x => x.Landmark).HasMaxLength(150);
        b.Property(x => x.Pincode).HasMaxLength(10);
        b.Property(x => x.Latitude).HasPrecision(9, 6);
        b.Property(x => x.Longitude).HasPrecision(9, 6);
        b.HasIndex(x => new { x.UserId, x.IsDefault });
        b.HasOne(x => x.User).WithMany(u => u.Addresses).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Locality).WithMany().HasForeignKey(x => x.LocalityId).OnDelete(DeleteBehavior.SetNull);
    }

    public void Configure(EntityTypeBuilder<ServiceCategory> b)
    {
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(140).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.IconUrl).HasMaxLength(500);
        b.Property(x => x.ImageUrl).HasMaxLength(500);
        b.HasIndex(x => x.Slug).IsUnique();
        b.HasOne(x => x.ParentCategory).WithMany(x => x.SubCategories).HasForeignKey(x => x.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<Service> b)
    {
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(170).IsRequired();
        b.Property(x => x.Summary).HasMaxLength(500);
        b.Property(x => x.BasePrice).HasPrecision(12, 2);
        b.Property(x => x.PlatformCommissionPercent).HasPrecision(5, 2);
        b.Property(x => x.TaxPercent).HasPrecision(5, 2);
        b.Property(x => x.ImageUrl).HasMaxLength(500);
        b.HasIndex(x => x.Slug).IsUnique();
        b.HasIndex(x => new { x.CategoryId, x.IsActive });
        b.HasOne(x => x.Category).WithMany(c => c.Services).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<ServicePackage> b)
    {
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.Price).HasPrecision(12, 2);
        b.HasOne(x => x.Service).WithMany(s => s.Packages).HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<ServiceImage> b)
    {
        b.Property(x => x.Url).HasMaxLength(500).IsRequired();
        b.HasOne(x => x.Service).WithMany(s => s.Images).HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<ApplicationSetting> b)
    {
        b.Property(x => x.Key).HasMaxLength(150).IsRequired();
        b.Property(x => x.Value).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Group).HasMaxLength(100);
        b.HasIndex(x => x.Key).IsUnique();
    }

    public void Configure(EntityTypeBuilder<CmsPage> b)
    {
        b.Property(x => x.Slug).HasMaxLength(150).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.HasIndex(x => x.Slug).IsUnique();
    }

    public void Configure(EntityTypeBuilder<Banner> b)
    {
        b.Property(x => x.Title).HasMaxLength(150).IsRequired();
        b.Property(x => x.Subtitle).HasMaxLength(300);
        b.Property(x => x.ImageUrl).HasMaxLength(500).IsRequired();
        b.Property(x => x.LinkUrl).HasMaxLength(500);
        b.Property(x => x.Placement).HasMaxLength(50).IsRequired();
        b.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.SetNull);
    }
}
