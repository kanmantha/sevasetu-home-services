using System;
using HomeServices.Domain.Common;
using HomeServices.Domain.Enums;

namespace HomeServices.Domain.Entities;

public class Coupon : BaseEntity
{
    public string Code { get; set; } = default!;
    public string? Description { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal? MaxDiscountAmount { get; set; }
    public decimal? MinOrderAmount { get; set; }
    public DateTime ValidFromUtc { get; set; }
    public DateTime ValidToUtc { get; set; }
    public int? MaxUsageCount { get; set; }
    public int? MaxUsagePerUser { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid? CityId { get; set; }
    public City? City { get; set; }
}

public class CouponUsage : BaseEntity
{
    public Guid CouponId { get; set; }
    public Coupon Coupon { get; set; } = default!;
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = default!;
    public Guid BookingId { get; set; }
    public Booking Booking { get; set; } = default!;
    public decimal DiscountAmount { get; set; }
    public DateTime UsedAtUtc { get; set; } = DateTime.UtcNow;
}

public class Payment : BaseEntity
{
    public Guid BookingId { get; set; }
    public Booking Booking { get; set; } = default!;
    public string Provider { get; set; } = "Razorpay";
    public string? ProviderOrderId { get; set; }
    public string? ProviderPaymentId { get; set; }
    public string? ProviderSignature { get; set; }
    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "INR";
    public DateTime? PaidAtUtc { get; set; }
    public string? FailureReason { get; set; }
    public string? IdempotencyKey { get; set; }
}

public class Refund : BaseEntity
{
    public Guid PaymentId { get; set; }
    public Payment Payment { get; set; } = default!;
    public Guid BookingId { get; set; }
    public Booking Booking { get; set; } = default!;
    public decimal Amount { get; set; }
    public string? ProviderRefundId { get; set; }
    public string Status { get; set; } = "Pending"; // Pending/Processed/Failed
    public string? Reason { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
}

public class CommissionTransaction : BaseEntity
{
    public Guid BookingId { get; set; }
    public Booking Booking { get; set; } = default!;
    public Guid? ProfessionalProfileId { get; set; }
    public ProfessionalProfile? ProfessionalProfile { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal CommissionPercent { get; set; }
    public decimal CommissionAmount { get; set; }
    public decimal ProfessionalEarning { get; set; }
    public DateTime CalculatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ProfessionalPayout : BaseEntity
{
    public Guid ProfessionalProfileId { get; set; }
    public ProfessionalProfile ProfessionalProfile { get; set; } = default!;
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Pending"; // Pending/Processed/Failed
    public string? Reference { get; set; }
    public DateTime PeriodStartUtc { get; set; }
    public DateTime PeriodEndUtc { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
}
