using HomeServices.Application.Interfaces;
using HomeServices.Domain.Entities;
using HomeServices.Domain.Enums;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.API.Controllers;

[ApiController]
[Route("api/v1/support")]
public class SupportController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _current;
    public SupportController(AppDbContext db, ICurrentUserService current) { _db = db; _current = current; }

    [Authorize]
    [HttpGet("tickets")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SupportTicketDto>>>> Tickets()
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var q = _db.SupportTickets.Include(t => t.Messages).AsQueryable();
        if (_current.Role != "Admin" && _current.Role != "Support") q = q.Where(t => t.UserId == userId);
        var list = await q.OrderByDescending(t => t.CreatedAtUtc).Take(100)
            .Select(t => new SupportTicketDto(t.Id, t.Subject, t.Description, t.Status.ToString(), t.Priority, t.BookingId, t.Messages.Count, t.CreatedAtUtc))
            .ToListAsync();
        return Ok(ApiResponse<IReadOnlyList<SupportTicketDto>>.Ok(list));
    }

    [Authorize]
    [HttpPost("tickets")]
    public async Task<ActionResult<ApiResponse<SupportTicketDto>>> Create(CreateTicketRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var t = new SupportTicket
        {
            UserId = userId.Value, Subject = req.Subject.Trim(), Description = req.Description.Trim(),
            Priority = string.IsNullOrWhiteSpace(req.Priority) ? "Medium" : req.Priority,
            BookingId = req.BookingId, Status = TicketStatus.Open
        };
        _db.SupportTickets.Add(t);
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<SupportTicketDto>.Ok(new SupportTicketDto(t.Id, t.Subject, t.Description, t.Status.ToString(), t.Priority, t.BookingId, 0, t.CreatedAtUtc), "Ticket raised."));
    }

    [Authorize]
    [HttpGet("tickets/{id:guid}/messages")]
    public async Task<ActionResult<ApiResponse<object>>> Messages(Guid id)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var ticket = await _db.SupportTickets.FindAsync(id);
        if (ticket == null) return NotFound();
        if (_current.Role != "Admin" && _current.Role != "Support" && ticket.UserId != userId) return Forbid();
        var msgs = await _db.SupportMessages.Include(m => m.SenderUser).Where(m => m.SupportTicketId == id)
            .OrderBy(m => m.CreatedAtUtc)
            .Select(m => new { m.Id, m.Message, Sender = m.SenderUser.FullName, m.CreatedAtUtc }).ToListAsync();
        return Ok(ApiResponse<object>.Ok(msgs));
    }

    [Authorize]
    [HttpPost("tickets/{id:guid}/messages")]
    public async Task<ActionResult<ApiResponse<object>>> AddMessage(Guid id, AddTicketMessageRequest req)
    {
        var userId = _current.UserId; if (userId == null) return Unauthorized();
        var ticket = await _db.SupportTickets.FindAsync(id);
        if (ticket == null) return NotFound();
        if (_current.Role != "Admin" && _current.Role != "Support" && ticket.UserId != userId) return Forbid();
        _db.SupportMessages.Add(new SupportMessage { SupportTicketId = id, SenderUserId = userId.Value, Message = req.Message.Trim() });
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { added = true }));
    }

    [Authorize(Roles = "Admin,Support")]
    [HttpPut("tickets/{id:guid}/status")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateStatus(Guid id, [FromBody] string status)
    {
        if (!Enum.TryParse<TicketStatus>(status, true, out var st)) return BadRequest(ApiResponse<object>.Fail("Invalid status."));
        var ticket = await _db.SupportTickets.FindAsync(id);
        if (ticket == null) return NotFound();
        ticket.Status = st;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { status = st.ToString() }));
    }
}
