using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ScholarTrack.Models;
using ScholarTrack.Services;

namespace ScholarTrack.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class BillingController : AppController
{
    private readonly BillingService _billing;

    public BillingController(BillingService billing) => _billing = billing;

    [HttpPost]
    public async Task<IActionResult> Generate(int programId, string? term)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            FlashError("Choose a term.");
            return RedirectToAction("Index", "Stipends", new { tab = "billing" });
        }

        var (statement, result) = await _billing.GenerateAsync(programId, term);
        if (result.Ok) Flash(result.Message); else FlashError(result.Message);
        return RedirectToAction("Index", "Stipends", new { tab = "billing", statementId = statement?.BillingId });
    }

    [HttpPost]
    public async Task<IActionResult> MarkPaid(int id)
    {
        var result = await _billing.MarkPaidAsync(id);
        if (result.Ok) Flash(result.Message); else FlashError(result.Message);
        return RedirectToAction("Index", "Stipends", new { tab = "billing", statementId = id });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _billing.DeleteUnpaidAsync(id);
        if (result.Ok) Flash(result.Message); else FlashError(result.Message);
        return RedirectToAction("Index", "Stipends", new { tab = "billing" });
    }
}
