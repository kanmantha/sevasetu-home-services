using System.Collections.Concurrent;
using HomeServices.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HomeServices.Infrastructure.Services;

public class MockOtpService : IOtpService
{
    private static readonly ConcurrentDictionary<string, (string Code, DateTime Expires)> Store = new();
    private readonly ILogger<MockOtpService> _logger;
    private readonly IConfiguration _config;

    public MockOtpService(ILogger<MockOtpService> logger, IConfiguration config)
    {
        _logger = logger;
        _config = config;
    }

    public Task<string> GenerateOtpAsync(string phoneNumber)
    {
        var code = _config["Otp:MockCode"] ?? "123456";
        Store[phoneNumber] = (code, DateTime.UtcNow.AddMinutes(10));
        _logger.LogInformation("DEV OTP for {Phone}: {Code}", phoneNumber, code);
        return Task.FromResult(code);
    }

    public Task<bool> VerifyOtpAsync(string phoneNumber, string code)
    {
        // In development mode accept configured mock code for any number to keep onboarding smooth.
        var mock = _config["Otp:MockCode"] ?? "123456";
        if (code == mock) return Task.FromResult(true);

        if (Store.TryGetValue(phoneNumber, out var entry))
        {
            return Task.FromResult(entry.Code == code && entry.Expires > DateTime.UtcNow);
        }
        return Task.FromResult(false);
    }
}
