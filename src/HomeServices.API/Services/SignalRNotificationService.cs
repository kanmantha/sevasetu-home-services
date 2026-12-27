using HomeServices.API.Hubs;
using HomeServices.Application.Interfaces;
using HomeServices.Domain.Entities;
using HomeServices.Domain.Enums;
using HomeServices.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;

namespace HomeServices.API.Services;

public class SignalRNotificationService : INotificationService
{
    private readonly AppDbContext _db;
    private readonly IHubContext<NotificationsHub> _hub;
    public SignalRNotificationService(AppDbContext db, IHubContext<NotificationsHub> hub) { _db = db; _hub = hub; }

    public async Task NotifyUserAsync(Guid userId, string title, string message, string category, string? referenceType = null, Guid? referenceId = null)
    {
        var n = new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            Category = category,
            Channel = NotificationChannel.InApp,
            ReferenceType = referenceType,
            ReferenceId = referenceId
        };
        _db.Notifications.Add(n);
        await _db.SaveChangesAsync();
        await _hub.Clients.Group($"user:{userId}").SendAsync("ReceiveNotification", new
        {
            id = n.Id,
            title = n.Title,
            message = n.Message,
            category = n.Category,
            createdAtUtc = n.CreatedAtUtc
        });
    }
}
