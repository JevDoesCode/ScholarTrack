using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

[Authorize(Roles = RoleNames.Student)]
public class MyStipendsController : AppController
{
    private readonly AppDbContext _db;
    private readonly FileStorageService _files;
    private readonly NotificationService _notes;

    public MyStipendsController(AppDbContext db, FileStorageService files, NotificationService notes)
    {
        _db = db;
        _files = files;
        _notes = notes;
    }

    public async Task<IActionResult> Index()
    {
        var items = await _db.Disbursements
            .Where(d => d.Application!.UserId == CurrentUserId)
            .OrderByDescending(d => d.DisbursementId).ToListAsync();

        var released = items.Where(d => d.IsReleased).ToList();
        return View(new MyStipendsVM
        {
            Items = items,
            ReleasedTotal = released.Sum(d => d.Amount),
            PendingTotal = items.Where(d => d.PaymentStatus == PayStatus.Pending).Sum(d => d.Amount),
            OnHoldTotal = items.Where(d => d.PaymentStatus == PayStatus.OnHold).Sum(d => d.Amount),
            ReleasedCount = released.Count,
            ReceiptsSent = released.Count(d => d.AckFilePath != null),
            NeedsReceipt = released.Where(d => d.AckFilePath == null).ToList()
        });
    }

    [HttpPost]
    public async Task<IActionResult> UploadReceipt(int id, IFormFile? file)
    {
        var d = await _db.Disbursements.Include(x => x.Application).ThenInclude(a => a!.User)
            .FirstOrDefaultAsync(x => x.DisbursementId == id && x.Application!.UserId == CurrentUserId);
        if (d == null) return NotFound();
        if (!d.IsReleased) { FlashError("You can upload an acknowledgment once the stipend is released."); return RedirectToAction(nameof(Index)); }

        var saved = await _files.SaveAsync(file);
        if (!saved.Ok) { FlashError(saved.Error ?? "The file could not be uploaded."); return RedirectToAction(nameof(Index)); }

        d.AckFilePath = saved.StoredName;
        d.AckOriginalName = saved.OriginalName;
        d.AckUploadedAt = DateTime.UtcNow;
        d.PaymentStatus = PayStatus.Claimed;

        await _notes.AddForRoleAsync(RoleNames.Admin,
            $"{d.Application!.User?.FullName} uploaded the signed acknowledgment for {d.Term}.", "/Stipends");
        await _db.SaveChangesAsync();
        Flash("Acknowledgment receipt uploaded. Thank you.");
        return RedirectToAction(nameof(Index));
    }
}
