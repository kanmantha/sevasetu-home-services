using HomeServices.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeServices.Infrastructure.Persistence.Configurations;

public class ProfessionalAndBookingConfig :
    IEntityTypeConfiguration<CustomerProfile>,
    IEntityTypeConfiguration<ProfessionalProfile>,
    IEntityTypeConfiguration<ProfessionalSkill>,
    IEntityTypeConfiguration<ProfessionalDocument>,
    IEntityTypeConfiguration<ProfessionalServiceArea>,
    IEntityTypeConfiguration<ProfessionalAvailability>,
    IEntityTypeConfiguration<Booking>,
    IEntityTypeConfiguration<BookingItem>,
    IEntityTypeConfiguration<BookingStatusHistory>,
    IEntityTypeConfiguration<BookingAssignment>,
    IEntityTypeConfiguration<Payment>,
    IEntityTypeConfiguration<Refund>,
    IEntityTypeConfiguration<Coupon>,
    IEntityTypeConfiguration<CouponUsage>,
    IEntityTypeConfiguration<CommissionTransaction>,
    IEntityTypeConfiguration<ProfessionalPayout>,
    IEntityTypeConfiguration<Review>,
    IEntityTypeConfiguration<Notification>,
    IEntityTypeConfiguration<SupportTicket>,
    IEntityTypeConfiguration<SupportMessage>,
    IEntityTypeConfiguration<AuditLog>,
    IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<CustomerProfile> b)
    {
        b.HasIndex(x => x.UserId).IsUnique();
        b.Property(x => x.Gender).HasMaxLength(20);
        b.HasOne(x => x.User).WithOne(u => u.CustomerProfile).HasForeignKey<CustomerProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<ProfessionalProfile> b)
    {
        b.HasIndex(x => x.UserId).IsUnique();
        b.Property(x => x.Bio).HasMaxLength(1000);
        b.Property(x => x.AadhaarNumberMasked).HasMaxLength(20);
        b.Property(x => x.PanNumberMasked).HasMaxLength(20);
        b.Property(x => x.AverageRating).HasPrecision(3, 2);
        b.Property(x => x.ServiceRadiusKm).HasPrecision(6, 2);
        b.HasOne(x => x.User).WithOne(u => u.ProfessionalProfile).HasForeignKey<ProfessionalProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.HomeCity).WithMany().HasForeignKey(x => x.HomeCityId).OnDelete(DeleteBehavior.SetNull);
    }

    public void Configure(EntityTypeBuilder<ProfessionalSkill> b)
    {
        b.HasIndex(x => new { x.ProfessionalProfileId, x.ServiceCategoryId, x.ServiceId }).IsUnique();
        b.HasOne(x => x.ProfessionalProfile).WithMany(p => p.Skills).HasForeignKey(x => x.ProfessionalProfileId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ServiceCategory).WithMany().HasForeignKey(x => x.ServiceCategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<ProfessionalDocument> b)
    {
        b.Property(x => x.DocumentType).HasMaxLength(50).IsRequired();
        b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.StoragePath).HasMaxLength(500).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.ReviewNotes).HasMaxLength(1000);
        b.HasIndex(x => new { x.ProfessionalProfileId, x.DocumentType });
        b.HasOne(x => x.ProfessionalProfile).WithMany(p => p.Documents).HasForeignKey(x => x.ProfessionalProfileId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<ProfessionalServiceArea> b)
    {
        b.Property(x => x.Pincode).HasMaxLength(10);
        b.HasIndex(x => new { x.ProfessionalProfileId, x.CityId, x.LocalityId, x.Pincode }).IsUnique();
        b.HasOne(x => x.ProfessionalProfile).WithMany(p => p.ServiceAreas).HasForeignKey(x => x.ProfessionalProfileId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.City).WithMany(c => c.ServiceAreas).HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Locality).WithMany().HasForeignKey(x => x.LocalityId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<ProfessionalAvailability> b)
    {
        b.HasIndex(x => new { x.ProfessionalProfileId, x.DayOfWeek, x.StartTime, x.EndTime }).IsUnique();
        b.HasOne(x => x.ProfessionalProfile).WithMany(p => p.Availabilities).HasForeignKey(x => x.ProfessionalProfileId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<Booking> b)
    {
        b.Property(x => x.BookingNumber).HasMaxLength(30).IsRequired();
        b.HasIndex(x => x.BookingNumber).IsUnique();
        b.Property(x => x.SubTotal).HasPrecision(12, 2);
        b.Property(x => x.TaxAmount).HasPrecision(12, 2);
        b.Property(x => x.DiscountAmount).HasPrecision(12, 2);
        b.Property(x => x.TotalAmount).HasPrecision(12, 2);
        b.Property(x => x.PlatformCommissionAmount).HasPrecision(12, 2);
        b.Property(x => x.ProfessionalEarningAmount).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(10);
        b.HasIndex(x => new { x.CityId, x.ScheduledDate, x.Status });
        b.HasIndex(x => new { x.CustomerUserId, x.CreatedAtUtc });
        b.HasOne(x => x.CustomerUser).WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Address).WithMany().HasForeignKey(x => x.AddressId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Locality).WithMany().HasForeignKey(x => x.LocalityId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Coupon).WithMany().HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.SetNull);
    }

    public void Configure(EntityTypeBuilder<BookingItem> b)
    {
        b.Property(x => x.UnitPrice).HasPrecision(12, 2);
        b.Property(x => x.LineTotal).HasPrecision(12, 2);
        b.HasOne(x => x.Booking).WithMany(bk => bk.Items).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Service).WithMany(s => s.BookingItems).HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ServicePackage).WithMany().HasForeignKey(x => x.ServicePackageId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<BookingStatusHistory> b)
    {
        b.Property(x => x.Notes).HasMaxLength(500);
        b.HasIndex(x => new { x.BookingId, x.ChangedAtUtc });
        b.HasOne(x => x.Booking).WithMany(b => b.StatusHistory).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<BookingAssignment> b)
    {
        b.Property(x => x.RejectionReason).HasMaxLength(500);
        b.HasIndex(x => new { x.BookingId, x.IsActive });
        b.HasIndex(x => new { x.ProfessionalProfileId, x.IsActive });
        b.HasOne(x => x.Booking).WithMany(b => b.Assignments).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ProfessionalProfile).WithMany(p => p.Assignments).HasForeignKey(x => x.ProfessionalProfileId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.Property(x => x.Provider).HasMaxLength(50);
        b.Property(x => x.ProviderOrderId).HasMaxLength(100);
        b.Property(x => x.ProviderPaymentId).HasMaxLength(100);
        b.Property(x => x.ProviderSignature).HasMaxLength(200);
        b.Property(x => x.Amount).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(10);
        b.Property(x => x.FailureReason).HasMaxLength(500);
        b.Property(x => x.IdempotencyKey).HasMaxLength(100);
        b.HasIndex(x => x.BookingId).IsUnique();
        b.HasIndex(x => x.ProviderOrderId);
        b.HasIndex(x => x.ProviderPaymentId);
        b.HasOne(x => x.Booking).WithOne(b => b.Payment).HasForeignKey<Payment>(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<Refund> b)
    {
        b.Property(x => x.Amount).HasPrecision(12, 2);
        b.Property(x => x.ProviderRefundId).HasMaxLength(100);
        b.Property(x => x.Status).HasMaxLength(30);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<Coupon> b)
    {
        b.Property(x => x.Code).HasMaxLength(40).IsRequired();
        b.Property(x => x.Description).HasMaxLength(300);
        b.Property(x => x.DiscountPercent).HasPrecision(5, 2);
        b.Property(x => x.MaxDiscountAmount).HasPrecision(12, 2);
        b.Property(x => x.MinOrderAmount).HasPrecision(12, 2);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.SetNull);
    }

    public void Configure(EntityTypeBuilder<CouponUsage> b)
    {
        b.Property(x => x.DiscountAmount).HasPrecision(12, 2);
        b.HasIndex(x => new { x.CouponId, x.UserId, x.BookingId }).IsUnique();
        b.HasOne(x => x.Coupon).WithMany().HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<CommissionTransaction> b)
    {
        b.Property(x => x.GrossAmount).HasPrecision(12, 2);
        b.Property(x => x.CommissionPercent).HasPrecision(5, 2);
        b.Property(x => x.CommissionAmount).HasPrecision(12, 2);
        b.Property(x => x.ProfessionalEarning).HasPrecision(12, 2);
        b.HasIndex(x => x.BookingId).IsUnique();
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ProfessionalProfile).WithMany().HasForeignKey(x => x.ProfessionalProfileId).OnDelete(DeleteBehavior.SetNull);
    }

    public void Configure(EntityTypeBuilder<ProfessionalPayout> b)
    {
        b.Property(x => x.Amount).HasPrecision(12, 2);
        b.Property(x => x.Status).HasMaxLength(30);
        b.Property(x => x.Reference).HasMaxLength(100);
        b.HasIndex(x => new { x.ProfessionalProfileId, x.PeriodStartUtc, x.PeriodEndUtc });
        b.HasOne(x => x.ProfessionalProfile).WithMany().HasForeignKey(x => x.ProfessionalProfileId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<Review> b)
    {
        b.Property(x => x.Comment).HasMaxLength(2000);
        b.HasIndex(x => x.BookingId).IsUnique();
        b.HasIndex(x => new { x.ProfessionalProfileId, x.IsVisible });
        b.HasOne(x => x.Booking).WithOne(b => b.Review).HasForeignKey<Review>(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.CustomerUser).WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ProfessionalProfile).WithMany().HasForeignKey(x => x.ProfessionalProfileId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.Property(x => x.Title).HasMaxLength(150).IsRequired();
        b.Property(x => x.Message).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Category).HasMaxLength(50);
        b.Property(x => x.ReferenceType).HasMaxLength(50);
        b.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAtUtc });
        b.HasOne(x => x.User).WithMany(u => u.Notifications).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<SupportTicket> b)
    {
        b.Property(x => x.Subject).HasMaxLength(200).IsRequired();
        b.Property(x => x.Priority).HasMaxLength(20);
        b.HasIndex(x => new { x.UserId, x.Status });
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.SetNull);
    }

    public void Configure(EntityTypeBuilder<SupportMessage> b)
    {
        b.Property(x => x.Message).HasMaxLength(2000).IsRequired();
        b.HasOne(x => x.SupportTicket).WithMany(t => t.Messages).HasForeignKey(x => x.SupportTicketId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.SenderUser).WithMany().HasForeignKey(x => x.SenderUserId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.Property(x => x.Action).HasMaxLength(100).IsRequired();
        b.Property(x => x.EntityName).HasMaxLength(100).IsRequired();
        b.Property(x => x.EntityId).HasMaxLength(100);
        b.Property(x => x.IpAddress).HasMaxLength(50);
        b.HasIndex(x => new { x.EntityName, x.EntityId });
        b.HasIndex(x => x.CreatedAtUtc);
    }

    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.Property(x => x.Token).HasMaxLength(500).IsRequired();
        b.HasIndex(x => x.Token).IsUnique();
        b.HasOne(x => x.User).WithMany(u => u.RefreshTokens).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
