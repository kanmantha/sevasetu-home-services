using HomeServices.Shared.Contracts;

namespace HomeServices.Application.Interfaces;

public interface IJwtTokenService
{
    Task<AuthResponse> CreateAuthResponseAsync(Guid userId, string? ipAddress);
}

public interface IOtpService
{
    Task<string> GenerateOtpAsync(string phoneNumber);
    Task<bool> VerifyOtpAsync(string phoneNumber, string code);
}

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Role { get; }
    string? Email { get; }
}

public interface INotificationService
{
    Task NotifyUserAsync(Guid userId, string title, string message, string category, string? referenceType = null, Guid? referenceId = null);
}

public interface IPaymentGateway
{
    Task<PaymentOrderResult> CreateOrderAsync(Guid bookingId, decimal amount, string currency, string receipt);
    bool VerifySignature(string orderId, string paymentId, string signature);
}

public record PaymentOrderResult(string OrderId, decimal Amount, string Currency, string KeyId, bool IsMock);
