namespace HomeServices.Domain.Enums;

public enum BookingStatus
{
    Pending = 0,
    Confirmed = 1,
    ProfessionalAssigned = 2,
    ProfessionalOnTheWay = 3,
    Arrived = 4,
    JobStarted = 5,
    JobCompleted = 6,
    PaymentCompleted = 7,
    Closed = 8,
    Rejected = 9,
    Cancelled = 10,
    Rescheduled = 11,
    RefundPending = 12,
    Refunded = 13,
    Disputed = 14
}

public enum PaymentStatus
{
    Pending = 0,
    Authorized = 1,
    Captured = 2,
    Failed = 3,
    Refunded = 4,
    PartiallyRefunded = 5
}

public enum PaymentMethod
{
    Upi = 0,
    CreditCard = 1,
    DebitCard = 2,
    NetBanking = 3,
    Cash = 4
}

public enum DocumentVerificationStatus
{
    Pending = 0,
    Submitted = 1,
    Approved = 2,
    Rejected = 3
}

public enum ProfessionalAvailabilityStatus
{
    Offline = 0,
    Online = 1,
    Busy = 2
}

public enum TicketStatus
{
    Open = 0,
    InProgress = 1,
    Resolved = 2,
    Closed = 3
}

public enum NotificationChannel
{
    InApp = 0,
    Sms = 1,
    Email = 2,
    WhatsApp = 3
}

public enum UserRole
{
    Customer = 0,
    Professional = 1,
    Admin = 2,
    Support = 3
}
