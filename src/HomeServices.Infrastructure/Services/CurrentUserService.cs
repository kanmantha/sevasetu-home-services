using System.Security.Claims;
using HomeServices.Application.Interfaces;
using Microsoft.AspNetCore.Http;

namespace HomeServices.Infrastructure.Services;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _http;
    public CurrentUserService(IHttpContextAccessor http) { _http = http; }
    public Guid? UserId
    {
        get
        {
            var v = _http.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? _http.HttpContext?.User?.FindFirstValue("sub");
            return Guid.TryParse(v, out var id) ? id : null;
        }
    }
    public string? Role => _http.HttpContext?.User?.FindFirstValue(ClaimTypes.Role);
    public string? Email => _http.HttpContext?.User?.FindFirstValue(ClaimTypes.Email);
}
