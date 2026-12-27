using System.Text;
using HomeServices.Domain.Enums;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.API.Controllers;

[ApiController]
[Route("api/v1/admin/reports")]
[Authorize(Roles = "Admin")]
public class ReportsController : ControllerBase
{
    private readonly AppDbContext _db;
    public ReportsController(AppDbContext db) { _db = db; }

    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<object>>> Summary([FromQuery] DateOnly? from, [FromQuery] DateOnly? to)
    {
        var q = _db.Bookings.Include(b => b.City).Include(b => b.Locality).Include(b => b.Items).ThenInclude(i => i.Service).AsQueryable();
        if (from.HasValue) q = q.Where(b => b.ScheduledDate >= from.Value);
        if (to.HasValue) q = q.Where(b => b.ScheduledDate <= to.Value);
        var bookings = await q.ToListAsync();

        var byCity = bookings.GroupBy(b => b.City.Name)
            .Select(g => new { name = g.Key, count = g.Count(), gv = g.Sum(x => x.TotalAmount) }).OrderByDescending(x => x.count).ToList();
        var byLocality = bookings.Where(b => b.Locality != null).GroupBy(b => b.Locality!.Name)
            .Select(g => new { name = g.Key, count = g.Count() }).OrderByDescending(x => x.count).Take(30).ToList();
        var byService = bookings.SelectMany(b => b.Items).GroupBy(i => i.Service.Name)
            .Select(g => new { name = g.Key, count = g.Sum(i => i.Quantity), gv = g.Sum(i => i.LineTotal) }).OrderByDescending(x => x.count).Take(30).ToList();
        var byStatus = bookings.GroupBy(b => b.Status)
            .Select(g => new { status = g.Key.ToString(), count = g.Count() }).ToList();
        var byDay = bookings.GroupBy(b => b.ScheduledDate)
            .Select(g => new { date = g.Key.ToString("yyyy-MM-dd"), count = g.Count(), gv = g.Sum(x => x.TotalAmount) })
            .OrderBy(x => x.date).Take(90).ToList();

        var completed = bookings.Where(b => b.Status is BookingStatus.JobCompleted or BookingStatus.PaymentCompleted or BookingStatus.Closed).ToList();
        var cancelled = bookings.Count(b => b.Status == BookingStatus.Cancelled);
        var gv = completed.Sum(b => b.TotalAmount);
        var revenue = completed.Sum(b => b.PlatformCommissionAmount);
        var proEarnings = completed.Sum(b => b.ProfessionalEarningAmount);
        var outstandingPayouts = await _db.ProfessionalPayouts.Where(p => p.Status == "Pending").SumAsync(p => (decimal?)p.Amount) ?? 0m;
        var averageRating = await _db.Reviews.Where(r => r.IsVisible).AnyAsync()
            ? Math.Round(await _db.Reviews.Where(r => r.IsVisible).AverageAsync(r => (decimal)r.Rating), 2) : 0m;

        return Ok(ApiResponse<object>.Ok(new
        {
            totalBookings = bookings.Count,
            completedBookings = completed.Count,
            cancelledBookings = cancelled,
            cancellationRate = bookings.Count == 0 ? 0m : Math.Round((decimal)cancelled / bookings.Count * 100, 2),
            grossBookingValue = gv,
            platformRevenue = revenue,
            professionalEarnings = proEarnings,
            outstandingPayouts,
            averageRating,
            cityWise = byCity,
            localityWise = byLocality,
            serviceWise = byService,
            statusWise = byStatus,
            daily = byDay
        }));
    }

    [HttpGet("bookings/export")]
    public async Task<IActionResult> Export([FromQuery] string format = "csv", [FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null)
    {
        var q = _db.Bookings.Include(b => b.City).Include(b => b.CustomerUser).AsQueryable();
        if (from.HasValue) q = q.Where(b => b.ScheduledDate >= from.Value);
        if (to.HasValue) q = q.Where(b => b.ScheduledDate <= to.Value);
        var rows = await q.OrderByDescending(b => b.CreatedAtUtc).Take(5000).ToListAsync();

        var headers = new[] { "BookingNumber", "Date", "Slot", "City", "Customer", "Status", "SubTotal", "Tax", "Discount", "Total", "Commission", "ProfessionalEarning" };
        var data = rows.Select(b => new[]
        {
            b.BookingNumber, b.ScheduledDate.ToString("yyyy-MM-dd"), b.ScheduledStartTime.ToString("HH:mm"),
            b.City.Name, b.CustomerUser.FullName ?? "", b.Status.ToString(),
            b.SubTotal.ToString("0.00"), b.TaxAmount.ToString("0.00"), b.DiscountAmount.ToString("0.00"),
            b.TotalAmount.ToString("0.00"), b.PlatformCommissionAmount.ToString("0.00"), b.ProfessionalEarningAmount.ToString("0.00")
        }).ToList();

        if (format.Equals("xls", StringComparison.OrdinalIgnoreCase))
        {
            var xml = new StringBuilder();
            xml.AppendLine("<?xml version=\"1.0\"?>");
            xml.AppendLine("<Workbook xmlns=\"urn:schemas-microsoft-com:office:spreadsheet\" xmlns:ss=\"urn:schemas-microsoft-com:office:spreadsheet\">");
            xml.AppendLine("<Worksheet ss:Name=\"Bookings\"><Table>");
            xml.AppendLine(RowXml(headers));
            foreach (var r in data) xml.AppendLine(RowXml(r));
            xml.AppendLine("</Table></Worksheet></Workbook>");
            return File(Encoding.UTF8.GetBytes(xml.ToString()), "application/vnd.ms-excel", $"sevasetu-bookings-{DateTime.UtcNow:yyyyMMdd}.xls");
        }

        var csv = new StringBuilder();
        csv.AppendLine(string.Join(",", headers.Select(Csv)));
        foreach (var r in data) csv.AppendLine(string.Join(",", r.Select(Csv)));
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv", $"sevasetu-bookings-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    private static string Csv(string value) => $"\"{(value ?? "").Replace("\"", "\"\"")}\"";

    private static string RowXml(IEnumerable<string> cells) =>
        "<Row>" + string.Concat(cells.Select(c => $"<Cell><Data ss:Type=\"String\">{System.Security.SecurityElement.Escape(c ?? "")}</Data></Cell>")) + "</Row>";
}
