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
[Route("api/v1/professionals/me/documents")]
[Authorize(Roles = "Professional")]
public class DocumentsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _current;
    private readonly ISecureFileStorage _storage;
    public DocumentsController(AppDbContext db, ICurrentUserService current, ISecureFileStorage storage)
    { _db = db; _current = current; _storage = storage; }

    private async Task<ProfessionalProfile?> MyProfileAsync()
    {
        var uid = _current.UserId;
        if (uid == null) return null;
        return await _db.ProfessionalProfiles.FirstOrDefaultAsync(p => p.UserId == uid.Value);
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<object>>> List()
    {
        var pro = await MyProfileAsync();
        if (pro == null) return NotFound(ApiResponse<object>.Fail("Professional profile not found."));
        var list = await _db.ProfessionalDocuments.Where(d => d.ProfessionalProfileId == pro.Id)
            .OrderByDescending(d => d.CreatedAtUtc)
            .Select(d => new { d.Id, d.DocumentType, d.FileName, d.ContentType, d.SizeBytes, status = d.Status.ToString(), d.ReviewNotes, d.CreatedAtUtc })
            .ToListAsync();
        return Ok(ApiResponse<object>.Ok(list));
    }

    [HttpPost("upload")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<object>>> Upload([FromForm] string documentType, [FromForm] IFormFile file)
    {
        var pro = await MyProfileAsync();
        if (pro == null) return NotFound(ApiResponse<object>.Fail("Professional profile not found."));
        if (string.IsNullOrWhiteSpace(documentType) || documentType.Length > 50)
            return BadRequest(ApiResponse<object>.Fail("Document type is required."));
        if (!_storage.IsAllowedContentType(file.ContentType, file.FileName))
            return BadRequest(ApiResponse<object>.Fail("Only PDF, JPG, PNG files up to 5 MB are accepted."));

        StoredFile stored;
        await using (var stream = file.OpenReadStream())
            stored = await _storage.SaveAsync("kyc", Path.GetFileName(file.FileName), file.ContentType, stream);

        var doc = new ProfessionalDocument
        {
            ProfessionalProfileId = pro.Id,
            DocumentType = documentType.Trim(),
            FileName = Path.GetFileName(file.FileName),
            StoragePath = stored.StoragePath,
            ContentType = file.ContentType,
            SizeBytes = stored.SizeBytes,
            Status = DocumentVerificationStatus.Submitted
        };
        _db.ProfessionalDocuments.Add(doc);
        pro.KycStatus = DocumentVerificationStatus.Submitted;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(new { doc.Id, doc.DocumentType, doc.Status, doc.SizeBytes }, "Document uploaded securely."));
    }

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id)
    {
        var pro = await MyProfileAsync();
        if (pro == null) return NotFound();
        var doc = await _db.ProfessionalDocuments.FirstOrDefaultAsync(d => d.Id == id && d.ProfessionalProfileId == pro.Id);
        if (doc == null) return NotFound();
        var stream = await _storage.OpenAsync(doc.StoragePath);
        return File(stream, doc.ContentType, doc.FileName);
    }
}

[ApiController]
[Route("api/v1/admin/documents")]
[Authorize(Roles = "Admin")]
public class AdminDocumentsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ISecureFileStorage _storage;
    private readonly INotificationService _notifications;
    public AdminDocumentsController(AppDbContext db, ISecureFileStorage storage, INotificationService notifications)
    { _db = db; _storage = storage; _notifications = notifications; }

    [HttpGet("pending")]
    public async Task<ActionResult<ApiResponse<object>>> Pending()
    {
        var list = await _db.ProfessionalDocuments.Include(d => d.ProfessionalProfile).ThenInclude(p => p.User)
            .Where(d => d.Status == DocumentVerificationStatus.Submitted)
            .OrderBy(d => d.CreatedAtUtc).Take(100)
            .Select(d => new { d.Id, d.DocumentType, d.FileName, d.ContentType, d.SizeBytes, d.Status, ProfessionalName = d.ProfessionalProfile.User.FullName, d.ProfessionalProfileId, d.CreatedAtUtc })
            .ToListAsync();
        return Ok(ApiResponse<object>.Ok(list));
    }

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id)
    {
        var doc = await _db.ProfessionalDocuments.FindAsync(id);
        if (doc == null) return NotFound();
        var stream = await _storage.OpenAsync(doc.StoragePath);
        return File(stream, doc.ContentType, doc.FileName);
    }

    public record ReviewDocumentRequest(bool Approve, string? Notes);

    [HttpPut("{id:guid}/review")]
    public async Task<ActionResult<ApiResponse<object>>> Review(Guid id, ReviewDocumentRequest req)
    {
        var doc = await _db.ProfessionalDocuments.FindAsync(id);
        if (doc == null) return NotFound();
        doc.Status = req.Approve ? DocumentVerificationStatus.Approved : DocumentVerificationStatus.Rejected;
        doc.ReviewNotes = req.Notes;
        doc.ReviewedAtUtc = DateTime.UtcNow;

        var pro = await _db.ProfessionalProfiles.Include(p => p.Documents).FirstOrDefaultAsync(p => p.Id == doc.ProfessionalProfileId);
        if (pro != null)
        {
            var statuses = pro.Documents.Select(d => d.Id == doc.Id ? doc.Status : d.Status).ToList();
            pro.KycStatus = statuses.Any(s => s == DocumentVerificationStatus.Rejected)
                ? DocumentVerificationStatus.Rejected
                : statuses.Count > 0 && statuses.All(s => s == DocumentVerificationStatus.Approved)
                    ? DocumentVerificationStatus.Approved
                    : DocumentVerificationStatus.Submitted;

            await _db.SaveChangesAsync();
            await _notifications.NotifyUserAsync(
                pro.UserId,
                req.Approve ? "KYC document approved" : "KYC document needs re-upload",
                req.Approve
                    ? $"Your {doc.DocumentType} document was approved."
                    : $"Your {doc.DocumentType} document was rejected. {(string.IsNullOrWhiteSpace(req.Notes) ? "Please upload a clearer copy." : req.Notes)}",
                "KYC", "ProfessionalDocument", doc.Id);
        }
        else
        {
            await _db.SaveChangesAsync();
        }
        return Ok(ApiResponse<object>.Ok(new { status = doc.Status.ToString(), kycStatus = pro?.KycStatus.ToString() }, "Document reviewed."));
    }
}
