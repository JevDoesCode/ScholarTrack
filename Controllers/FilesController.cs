using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;

namespace ScholarTrack.Controllers;

/// <summary>Serves uploaded files only to the owner, evaluators and admins. Files are never public.</summary>
[Authorize]
public class FilesController : AppController
{
    private readonly AppDbContext _db;
    private readonly FileStorageService _files;

    public FilesController(AppDbContext db, FileStorageService files)
    {
        _db = db;
        _files = files;
    }

    private bool IsStaff => User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Evaluator);

    private IActionResult Serve(string? storedName, string? originalName)
    {
        var stream = _files.Open(storedName);
        if (stream == null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Disposition"] = $"inline; filename=\"{Uri.EscapeDataString(originalName ?? "file")}\"";
        return File(stream, FileRules.ContentType(storedName ?? ""));
    }

    public async Task<IActionResult> Document(int id)
    {
        var d = await _db.Documents.Include(x => x.Application).FirstOrDefaultAsync(x => x.DocumentId == id);
        if (d?.Application == null) return NotFound();
        if (!IsStaff && d.Application.UserId != CurrentUserId) return Forbid();
        return Serve(d.StoredFileName, d.OriginalFileName);
    }

    public async Task<IActionResult> GradeProof(int id)
    {
        var t = await _db.TermRecords.Include(x => x.Application).FirstOrDefaultAsync(x => x.TermRecordId == id);
        if (t?.Application == null) return NotFound();
        if (!IsStaff && t.Application.UserId != CurrentUserId) return Forbid();
        return Serve(t.ProofStoredName, t.ProofOriginalName);
    }

    public async Task<IActionResult> Receipt(int id)
    {
        var d = await _db.Disbursements.Include(x => x.Application).FirstOrDefaultAsync(x => x.DisbursementId == id);
        if (d?.Application == null) return NotFound();
        bool allowed = User.IsInRole(RoleNames.Admin) || d.Application.UserId == CurrentUserId;
        if (!allowed) return Forbid();
        return Serve(d.AckFilePath, d.AckOriginalName);
    }
}
