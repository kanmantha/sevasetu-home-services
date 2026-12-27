using System;
using System.Collections.Generic;
using HomeServices.Domain.Common;
using HomeServices.Domain.Enums;

namespace HomeServices.Domain.Entities;

public class Booking : BaseEntity
{
    public string BookingNumber { get; set; } = default!;
    public Guid CustomerUserId { get; set; }
    public ApplicationUser CustomerUser { get; set; } = default!;
    public Guid AddressId { get; set; }
    public UserAddress Address { get; set; } = default!;
    public Guid CityId { get; set; }
    public City City { get; set; } = default!;
    public Guid? LocalityId { get; set; }
    public Locality? Locality { get; set; }

    public DateOnly ScheduledDate { get; set; }
    public TimeOnly ScheduledStartTime { get; set; }
    public TimeOnly ScheduledEndTime { get; set; }
    public bool IsInstant { get; set; }

    public BookingStatus Status { get; set; } = BookingStatus.Pending;
    public string? CustomerNotes { get; set; }
    public string? CancellationReason { get; set; }

    public decimal SubTotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PlatformCommissionAmount { get; set; }
    public decimal ProfessionalEarningAmount { get; set; }
    public string Currency { get; set; } = "INR";

    public Guid? CouponId { get; set; }
    public Coupon? Coupon { get; set; }

    public ICollection<BookingItem> Items { get; set; } = new List<BookingItem>();
    public ICollection<BookingStatusHistory> StatusHistory { get; set; } = new List<BookingStatusHistory>();
    public ICollection<BookingAssignment> Assignments { get; set; } = new List<BookingAssignment>();
    public Payment? Payment { get; set; }
    public Review? Review { get; set; }
}

public class BookingItem : BaseEntity
{
    public Guid BookingId { get; set; }
    public Booking Booking { get; set; } = default!;
    public Guid ServiceId { get; set; }
    public Service Service { get; set; } = default!;
    public Guid? ServicePackageId { get; set; }
    public ServicePackage? ServicePackage { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}

public class BookingStatusHistory : BaseEntity
{
    public Guid BookingId { get; set; }
    public Booking Booking { get; set; } = default!;
    public BookingStatus FromStatus { get; set; }
    public BookingStatus ToStatus { get; set; }
    public string? Notes { get; set; }
    public Guid? ChangedByUserId { get; set; }
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
}

public class BookingAssignment : BaseEntity
{
    public Guid BookingId { get; set; }
    public Booking Booking { get; set; } = default!;
    public Guid ProfessionalProfileId { get; set; }
    public ProfessionalProfile ProfessionalProfile { get; set; } = default!;
    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? AssignedByUserId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? AcceptedAtUtc { get; set; }
    public DateTime? RejectedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
}
