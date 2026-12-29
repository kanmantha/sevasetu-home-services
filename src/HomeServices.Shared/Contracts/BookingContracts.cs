namespace HomeServices.Shared.Contracts;

public record BookingItemRequest(Guid ServiceId, Guid? ServicePackageId, int Quantity);
public record CreateBookingRequest(
    Guid AddressId,
    DateOnly ScheduledDate,
    TimeOnly ScheduledStartTime,
    bool IsInstant,
    string? CustomerNotes,
    string? CouponCode,
    IReadOnlyList<BookingItemRequest> Items,
    string PaymentMethod);

public record BookingSummaryDto(Guid Id, string BookingNumber, string Status, DateOnly ScheduledDate, TimeOnly ScheduledStartTime, decimal TotalAmount, string Currency, string? ServiceName, string? CityName, decimal? ProfessionalEarningAmount = null);
public record BookingDetailDto(
    Guid Id,
    string BookingNumber,
    string Status,
    DateOnly ScheduledDate,
    TimeOnly ScheduledStartTime,
    TimeOnly ScheduledEndTime,
    string AddressLine,
    string CityName,
    string? LocalityName,
    decimal SubTotal,
    decimal TaxAmount,
    decimal DiscountAmount,
    decimal TotalAmount,
    decimal PlatformCommissionAmount,
    decimal ProfessionalEarningAmount,
    string Currency,
    string? CustomerName,
    string? ProfessionalName,
    IReadOnlyList<BookingLineDto> Items,
    IReadOnlyList<BookingStatusDto> History);

public record BookingLineDto(string ServiceName, string? PackageName, int Quantity, decimal UnitPrice, decimal LineTotal);
public record BookingStatusDto(string FromStatus, string ToStatus, string? Notes, DateTime ChangedAtUtc, string? ChangedBy);

public record UpdateBookingStatusRequest(string Status, string? Notes);
public record AssignProfessionalRequest(Guid ProfessionalProfileId);
public record AvailabilitySlotDto(DateOnly Date, TimeOnly Start, TimeOnly End, bool IsAvailable);
