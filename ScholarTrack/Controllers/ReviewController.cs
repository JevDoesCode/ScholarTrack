using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Helpers;
using ScholarTrack.Models;
using ScholarTrack.Services;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

[Authorize(Roles = RoleNames.Evaluator + "," + RoleNames.Admin)]
public class ReviewController : AppController
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notes;
    private readonly DisbursementService _disb;

    public ReviewController(AppDbContext db, NotificationService notes, DisbursementService disb)
    {
        _db = db;
        _notes = notes;
        _disb = disb;
    }

    public async Task<IActionResult> Queue(string filter = "all", string? q = null, int page = 1)
    {
        var open = _db.Applications.Where(a => a.Status == AppStatus.Submitted || a.Status == AppStatus.UnderReview);

        var vmAll = await open.CountAsync();
        var vmSubmitted = await open.CountAsync(a => a.Status == AppStatus.Submitted);
        var vmReview = await open.CountAsync(a => a.Status == AppStatus.UnderReview);
        var vmIneligible = await open.CountAsync(a => !a.IsEligible);

        var query = open;
        if (filter == "submitted") query = query.Where(a => a.Status == AppStatus.Submitted);
        else if (filter == "review") query = query.Where(a => a.Status == AppStatus.UnderReview);
        else if (filter == "ineligible") query = query.Where(a => !a.IsEligible);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a => a.User!.FullName.Contains(term) || a.StudentId.Contains(term) || a.Program!.Name.Contains(term));
        }

        var rows = await PagedList<QueueRow>.CreateAsync(
            query.OrderBy(a => a.SubmittedAt).Select(a => new QueueRow
            {
                ApplicationId = a.ApplicationId,
                Name = a.User!.FullName,
                StudentId = a.StudentId,
                Program = a.Program!.Name,
                Gwa = a.Gwa,
                Status = a.Status,
                IsEligible = a.IsEligible,
                RubricScore = a.RubricScore,
                SubmittedAt = a.SubmittedAt
            }), page, 10);

        return View(new ReviewQueueVM
        {
            Rows = rows,
            All = vmAll,
            Submitted = vmSubmitted,
            UnderReview = vmReview,
            Ineligible = vmIneligible,
            Filter = filter,
            Q = q
        });
    }

    private IQueryable<ScholarApplication> CaseQuery() => _db.Applications
        .Include(a => a.User)
        .Include(a => a.Program).ThenInclude(p => p!.Criteria)
        .Include(a => a.Documents)
        .Include(a => a.RubricScores)
        .Include(a => a.Comments).ThenInclude(c => c.User);

    public async Task<IActionResult> Case(int id)
    {
        var app = await CaseQuery().FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (app == null || app.Status == AppStatus.Draft) return NotFound();

        var criteriaIds = app.Program!.Criteria.Select(c => c.CriterionId).ToHashSet();
        var scores = app.RubricScores.Where(s => criteriaIds.Contains(s.CriterionId))
            .ToDictionary(s => s.CriterionId, s => s.Score);

        return View(new ReviewCaseVM
        {
            App = app,
            Eligibility = EligibilityRules.Evaluate(app.Program, app.Course, app.YearLevel, app.Gwa),
            Scores = scores,
            Total = app.RubricScore
        });
    }

    [HttpPost]
    public async Task<IActionResult> VerifyDocument(int id, int documentId, bool verified)
    {
        var app = await _db.Applications.Include(a => a.Documents).FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (app == null || app.Status == AppStatus.Draft) return NotFound();
        var doc = app.Documents.FirstOrDefault(d => d.DocumentId == documentId && !d.IsDeleted);
        if (doc == null) return NotFound();

        var me = await _db.Users.FirstAsync(u => u.Id == CurrentUserId);
        doc.IsVerified = verified;
        doc.VerifiedBy = verified ? me.FullName : null;
        app.RequirementStatus = RequirementRules.Compute(app.Documents);
        if (app.ReviewerId == null) app.ReviewerId = CurrentUserId;
        _notes.Add(app.UserId,
            verified ? $"Your {doc.DocumentType} was verified." : $"Your {doc.DocumentType} verification was removed.",
            $"/Applications/Details/{id}");
        await _db.SaveChangesAsync();
        await _disb.ReevaluateAsync(id);

        Flash(verified ? $"{doc.DocumentType} marked as verified." : $"{doc.DocumentType} verification removed.");
        return RedirectToAction(nameof(Case), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Decide(int id, string decision, string? comment, Dictionary<int, decimal?>? scores)
    {
        var app = await CaseQuery().FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (app == null || app.Status == AppStatus.Draft) return NotFound();
        if (app.Status == AppStatus.Approved || app.Status == AppStatus.Rejected)
        {
            FlashError("This application has already been decided.");
            return RedirectToAction(nameof(Case), new { id });
        }

        comment = (comment ?? "").Trim();
        var criteria = app.Program!.Criteria.ToList();
        scores ??= new Dictionary<int, decimal?>();

        // Validate and store rubric scores (0 to 100 per criterion). Scores belong to the Evaluator; the Admin sees them read-only.
        bool isAdmin = User.IsInRole(RoleNames.Admin);
        foreach (var c in isAdmin ? new List<RubricCriterion>() : criteria)
        {
            if (!scores.TryGetValue(c.CriterionId, out var v) || v == null) continue;
            if (v < 0 || v > 100)
            {
                FlashError($"The score for \"{c.Name}\" must be between 0 and 100.");
                return RedirectToAction(nameof(Case), new { id });
            }
            var existing = app.RubricScores.FirstOrDefault(s => s.CriterionId == c.CriterionId);
            if (existing != null) existing.Score = v.Value;
            else app.RubricScores.Add(new RubricScore { ApplicationId = id, CriterionId = c.CriterionId, Score = v.Value });
        }

        bool allScored = criteria.All(c => app.RubricScores.Any(s => s.CriterionId == c.CriterionId));
        app.RubricScore = criteria.Count > 0 && allScored
            ? RubricCalculator.Total(criteria.Select(c => (app.RubricScores.First(s => s.CriterionId == c.CriterionId).Score, c.Weight)))
            : null;

        var now = DateTime.UtcNow;
        app.ReviewerId = CurrentUserId;
        app.UpdatedAt = now;
        string flash;

        switch (decision)
        {
            case "start":
                if (app.Status == AppStatus.Submitted) app.Status = AppStatus.UnderReview;
                _notes.Add(app.UserId, $"Your application #{id} is now under review.", $"/Applications/Details/{id}");
                flash = "Review started.";
                break;

            case "save":
                if (app.Status == AppStatus.Submitted) app.Status = AppStatus.UnderReview;
                flash = "Scores saved.";
                break;

            case "revision":
                if (comment.Length == 0)
                {
                    FlashError("Add a comment so the student knows what to fix.");
                    return RedirectToAction(nameof(Case), new { id });
                }
                app.Status = AppStatus.NeedsRevision;
                _notes.Add(app.UserId, $"Your application #{id} needs changes. Open it to read the comment.", $"/Applications/Details/{id}");
                flash = "Revision requested. The student was notified.";
                break;

            case "reject":
                app.Status = AppStatus.Rejected;
                app.DecidedAt = now;
                _notes.Add(app.UserId, $"Your application #{id} was not approved.", $"/Applications/Details/{id}");
                flash = "Application rejected.";
                break;

            case "approve":
                if (criteria.Count > 0 && !allScored)
                {
                    FlashError("Score every rubric criterion before approving.");
                    return RedirectToAction(nameof(Case), new { id });
                }
                app.Status = AppStatus.Approved;
                app.DecidedAt = now;
                app.RequirementStatus = RequirementRules.Compute(app.Documents);
                _notes.Add(app.UserId, $"Congratulations! Your application #{id} was approved.", $"/Applications/Details/{id}");
                flash = "Application approved. The student is now a scholar.";
                break;

            default:
                return BadRequest();
        }

        if (comment.Length > 0)
            _db.Comments.Add(new ApplicationComment { ApplicationId = id, UserId = CurrentUserId, Message = comment.Length > 2000 ? comment[..2000] : comment });

        await _db.SaveChangesAsync();
        Flash(flash);
        return RedirectToAction(nameof(Case), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Comment(int id, string? message)
    {
        var app = await _db.Applications.FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (app == null || app.Status == AppStatus.Draft) return NotFound();

        message = (message ?? "").Trim();
        if (message.Length == 0) { FlashError("Write a comment first."); return RedirectToAction(nameof(Case), new { id }); }
        if (message.Length > 2000) message = message[..2000];

        _db.Comments.Add(new ApplicationComment { ApplicationId = id, UserId = CurrentUserId, Message = message });
        _notes.Add(app.UserId, $"New comment on your application #{id}.", $"/Applications/Details/{id}");
        await _db.SaveChangesAsync();
        Flash("Comment posted.");
        return RedirectToAction(nameof(Case), new { id });
    }
}
