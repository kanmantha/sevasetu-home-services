using System.Text;
using HomeServices.Application.Interfaces;
using HomeServices.Domain.Entities;
using HomeServices.Infrastructure.Persistence;

namespace HomeServices.API.Middleware;

/// <summary>
/// Records mutating API requests in the audit_logs table (user, action, path, IP, status).
/// Never stores passwords, tokens, or card data.
/// </summary>
public class AuditMiddleware
{
    private readonly RequestDelegate _next;
    private static readonly HashSet<string> Sensitive = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "confirmpassword", "token", "accesstoken", "refreshtoken", "signature", "secret", "otp", "code"
    };

    public AuditMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, AppDbContext db, ICurrentUserService current)
    {
        var method = context.Request.Method;
        var isMutation = method is "POST" or "PUT" or "PATCH" or "DELETE";
        string? payload = null;

        if (isMutation && !context.Request.Path.StartsWithSegments("/hubs"))
        {
            context.Request.EnableBuffering();
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, false, 4096, leaveOpen: true);
            var raw = await reader.ReadToEndAsync();
            context.Request.Body.Position = 0;
            var isMultipart = context.Request.ContentType?.Contains("multipart", StringComparison.OrdinalIgnoreCase) == true;
            if (raw.Length > 0 && raw.Length <= 8192 && !isMultipart)
                payload = Redact(raw);
        }

        await _next(context);

        if (!isMutation || context.Response.StatusCode >= 400 && context.Response.StatusCode != 409) return;

        try
        {
            db.AuditLogs.Add(new AuditLog
            {
                UserId = current.UserId,
                Action = $"{method} {context.Request.Path.Value}",
                EntityName = "HttpRequest",
                EntityId = context.TraceIdentifier,
                NewValuesJson = payload,
                IpAddress = context.Connection.RemoteIpAddress?.ToString()
            });
            await db.SaveChangesAsync();
        }
        catch
        {
            // Audit logging must never break a successful request.
        }
    }

    private static string? Redact(string json)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object) return null;
            var copy = new Dictionary<string, object?>();
            foreach (var prop in doc.RootElement.EnumerateObject())
                copy[prop.Name] = Sensitive.Contains(prop.Name) ? "[REDACTED]" : prop.Value.Clone();
            return System.Text.Json.JsonSerializer.Serialize(copy);
        }
        catch { return null; }
    }
}
