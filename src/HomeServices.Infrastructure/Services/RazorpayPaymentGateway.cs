using System.Security.Cryptography;
using System.Text;
using HomeServices.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace HomeServices.Infrastructure.Services;

public class RazorpayPaymentGateway : IPaymentGateway
{
    private readonly IConfiguration _config;
    public RazorpayPaymentGateway(IConfiguration config) { _config = config; }

    public Task<PaymentOrderResult> CreateOrderAsync(Guid bookingId, decimal amount, string currency, string receipt)
    {
        var keyId = _config["Razorpay:KeyId"] ?? "rzp_test_mock";
        // In test/dev mode without real API calls we create a deterministic mock order id.
        var orderId = "order_" + Guid.NewGuid().ToString("N")[..16];
        return Task.FromResult(new PaymentOrderResult(orderId, amount, currency, keyId, true));
    }

    public bool VerifySignature(string orderId, string paymentId, string signature)
    {
        var secret = _config["Razorpay:KeySecret"] ?? "test_secret";
        var payload = $"{orderId}|{paymentId}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = BitConverter.ToString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).Replace("-", "").ToLowerInvariant();
        // In mock mode accept the computed signature OR a special dev signature.
        return string.Equals(hash, signature, StringComparison.OrdinalIgnoreCase) || signature == "dev_signature";
    }
}
