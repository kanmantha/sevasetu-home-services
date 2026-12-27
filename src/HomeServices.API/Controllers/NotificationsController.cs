using HomeServices.Application.Interfaces;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.API.Controllers;

[ApiController]
[Route("api/v1/notifications")]
public class NotificationsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _current;
    private readonly INotificationService _notifications;
    public NotificationsController(AppDbContext db, ICurrentUserService current, INotificationService notifications)
    { _db = db; _current = current; _notifications = notifications; }

    [Authorize]
    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<NotificationDto>>>> Mine([FromQuery] bool unreadOnly = false)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var q = _db.Notifications.Where(n => n.UserId == userId.Value);
        if (unreadOnly) q = q.Where(n => !n.IsRead);
        var list = await q.OrderByDescending(n => n.CreatedAtUtc).Take(100)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.Category ?? "", n.IsRead, n.CreatedAtUtc, n.ReferenceType, n.ReferenceId))
            .ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<NotificationDto>>.Ok(list));
    }

    public record MarkReadRequest(Guid? NotificationId, bool All = false);

    [Authorize]
    [HttpPost("read")]
    public async Task<ActionResult<ApiResponse<object>>> MarkRead(MarkReadRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var q = _db.Notifications.Where(n => n.UserId == userId.Value && !n.IsRead);
        if (req.NotificationId.HasValue) q = q.Where(n => n.Id == req.NotificationId.Value);
        foreach (var n in await q.ToListAsync()) { n.IsRead = true; n.ReadAtUtc = DateTime.UtcNow; }
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { updated = true }));
    }

    public record BroadcastRequest(string Title, string Message, string Category, string? Role);

    [Authorize(Roles = "Admin")]
    [HttpPost("broadcast")]
    public async Task<ActionResult<ApiResponse<object>>> Broadcast(BroadcastRequest req)
    {
        var users = _db.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(req.Role))
        {
            var ids = await _db.UserRoles.Join(_db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
                .Where(x => x.Name == req.Role).Select(x => x.UserId).ToListAsync();
            users = users.Where(u => ids.Contains(u.Id));
        }
        var targetIds = await users.Select(u => u.Id).ToListAsync();
        foreach (var id in targetIds)
            await _notifications.NotifyUserAsync(id, req.Title, req.Message, req.Category);
        return Ok(ApiResponse<object>.Ok(new { sent = targetIds.Count }, "Notifications sent."));
    }
}
