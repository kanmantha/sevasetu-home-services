using System;
using System.Collections.Generic;
using HomeServices.Domain.Common;
using HomeServices.Domain.Enums;

namespace HomeServices.Domain.Entities;

public class CustomerProfile : BaseEntity
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = default!;
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
}

public class ProfessionalProfile : BaseEntity
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = default!;
    public string? Bio { get; set; }
    public int? ExperienceYears { get; set; }
    public string? AadhaarNumberMasked { get; set; }
    public string? PanNumberMasked { get; set; }
    public DocumentVerificationStatus KycStatus { get; set; } = DocumentVerificationStatus.Pending;
    public DocumentVerificationStatus PoliceVerificationStatus { get; set; } = DocumentVerificationStatus.Pending;
    public bool IsApproved { get; set; }
    public bool IsSuspended { get; set; }
    public decimal AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public decimal ServiceRadiusKm { get; set; } = 10;
    public ProfessionalAvailabilityStatus AvailabilityStatus { get; set; } = ProfessionalAvailabilityStatus.Offline;
    public Guid? HomeCityId { get; set; }
    public City? HomeCity { get; set; }

    public ICollection<ProfessionalSkill> Skills { get; set; } = new List<ProfessionalSkill>();
    public ICollection<ProfessionalDocument> Documents { get; set; } = new List<ProfessionalDocument>();
    public ICollection<ProfessionalServiceArea> ServiceAreas { get; set; } = new List<ProfessionalServiceArea>();
    public ICollection<ProfessionalAvailability> Availabilities { get; set; } = new List<ProfessionalAvailability>();
    public ICollection<BookingAssignment> Assignments { get; set; } = new List<BookingAssignment>();
}

public class ProfessionalSkill : BaseEntity
{
    public Guid ProfessionalProfileId { get; set; }
    public ProfessionalProfile ProfessionalProfile { get; set; } = default!;
    public Guid ServiceCategoryId { get; set; }
    public ServiceCategory ServiceCategory { get; set; } = default!;
    public Guid? ServiceId { get; set; }
    public Service? Service { get; set; }
}

public class ProfessionalDocument : BaseEntity
{
    public Guid ProfessionalProfileId { get; set; }
    public ProfessionalProfile ProfessionalProfile { get; set; } = default!;
    public string DocumentType { get; set; } = default!; // Aadhaar, PAN, AddressProof, etc.
    public string FileName { get; set; } = default!;
    public string StoragePath { get; set; } = default!; // internal path, never public
    public string ContentType { get; set; } = default!;
    public long SizeBytes { get; set; }
    public DocumentVerificationStatus Status { get; set; } = DocumentVerificationStatus.Submitted;
    public string? ReviewerUserId { get; set; }
    public string? ReviewNotes { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
}

public class ProfessionalServiceArea : BaseEntity
{
    public Guid ProfessionalProfileId { get; set; }
    public ProfessionalProfile ProfessionalProfile { get; set; } = default!;
    public Guid CityId { get; set; }
    public City City { get; set; } = default!;
    public Guid? LocalityId { get; set; }
    public Locality? Locality { get; set; }
    public string? Pincode { get; set; }
}

public class ProfessionalAvailability : BaseEntity
{
    public Guid ProfessionalProfileId { get; set; }
    public ProfessionalProfile ProfessionalProfile { get; set; } = default!;
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsAvailable { get; set; } = true;
}
