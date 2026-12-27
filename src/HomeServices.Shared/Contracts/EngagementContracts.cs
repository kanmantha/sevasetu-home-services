namespace HomeServices.Shared.Contracts;

public record CreateReviewRequest(Guid BookingId, int Rating, string? Comment);
public record ReviewDto(Guid Id, Guid BookingId, Guid ProfessionalProfileId, string? ProfessionalName, int Rating, string? Comment, string CustomerName, DateTime CreatedAtUtc, bool IsVisible);

public record CreateTicketRequest(string Subject, string Description, string Priority, Guid? BookingId);
public record AddTicketMessageRequest(string Message);
public record SupportTicketDto(Guid Id, string Subject, string Description, string Status, string Priority, Guid? BookingId, int MessageCount, DateTime CreatedAtUtc);

public record NotificationDto(Guid Id, string Title, string Message, string Category, bool IsRead, DateTime CreatedAtUtc, string? ReferenceType, Guid? ReferenceId);

public record ValidateCouponRequest(string CouponCode, decimal OrderAmount, Guid? CityId);
public record CouponValidationDto(bool IsValid, string? Message, decimal DiscountAmount, string? Code);

public record CreateRefundRequest(Guid BookingId, decimal Amount, string Reason);
public record RefundDto(Guid Id, Guid BookingId, decimal Amount, string Status, string? Reason, DateTime? ProcessedAtUtc);
