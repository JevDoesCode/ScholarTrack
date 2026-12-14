using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;

namespace ScholarTrack.Controllers;

public class NavItem
{
    public string Label { get; init; } = "";
    public string Icon { get; init; } = "";
    public string Controller { get; init; } = "";
    public string Action { get; init; } = "Index";
    public string[] ActiveControllers { get; init; } = Array.Empty<string>();
    public int Badge { get; init; }
}

public class SidebarVM
{
    public string FullName { get; init; } = "";
    public string Role { get; init; } = "";
    public List<NavItem> Items { get; init; } = new();
    public string CurrentController { get; init; } = "";
}

public class SidebarViewComponent : ViewComponent
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public SidebarViewComponent(AppDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var user = await _users.GetUserAsync(UserClaimsPrincipal);
        var items = new List<NavItem>();
        string role;

        if (UserClaimsPrincipal.IsInRole(RoleNames.Admin))
        {
            role = RoleNames.Admin;
            int awaiting = await _db.Applications.CountAsync(a => a.Status == AppStatus.Submitted || a.Status == AppStatus.UnderReview);
            int onHold = await _db.Disbursements.CountAsync(d => d.PaymentStatus == PayStatus.OnHold);
            items.Add(new NavItem { Label = "Dashboard", Icon = "grid", Controller = "Dashboard", ActiveControllers = new[] { "Dashboard" } });
            items.Add(new NavItem { Label = "Applications", Icon = "file", Controller = "Applications", Action = "All", ActiveControllers = new[] { "Applications", "Review" }, Badge = awaiting });
            items.Add(new NavItem { Label = "Scholars", Icon = "users", Controller = "Scholars", ActiveControllers = new[] { "Scholars" } });
            items.Add(new NavItem { Label = "Stipends & billing", Icon = "card", Controller = "Stipends", ActiveControllers = new[] { "Stipends", "Billing" }, Badge = onHold });
            items.Add(new NavItem { Label = "Programs", Icon = "sliders", Controller = "Programs", ActiveControllers = new[] { "Programs" } });
            items.Add(new NavItem { Label = "Users", Icon = "user", Controller = "Users", ActiveControllers = new[] { "Users" } });
        }
        else if (UserClaimsPrincipal.IsInRole(RoleNames.Evaluator))
        {
            role = RoleNames.Evaluator;
            int awaiting = await _db.Applications.CountAsync(a => a.Status == AppStatus.Submitted || a.Status == AppStatus.UnderReview);
            int grades = await _db.TermRecords.CountAsync(t => !t.IsGradeVerified && t.Application!.Status == AppStatus.Approved);
            items.Add(new NavItem { Label = "Dashboard", Icon = "grid", Controller = "Dashboard", ActiveControllers = new[] { "Dashboard" } });
            items.Add(new NavItem { Label = "Review queue", Icon = "list", Controller = "Review", Action = "Queue", ActiveControllers = new[] { "Review" }, Badge = awaiting });
            items.Add(new NavItem { Label = "Grade verification", Icon = "shield", Controller = "GradeVerification", ActiveControllers = new[] { "GradeVerification" }, Badge = grades });
        }
        else
        {
            role = RoleNames.Student;
            items.Add(new NavItem { Label = "Dashboard", Icon = "grid", Controller = "Dashboard", ActiveControllers = new[] { "Dashboard" } });
            items.Add(new NavItem { Label = "My applications", Icon = "file", Controller = "Applications", ActiveControllers = new[] { "Applications" } });
            items.Add(new NavItem { Label = "GWA calculator", Icon = "calc", Controller = "Gwa", ActiveControllers = new[] { "Gwa" } });
            items.Add(new NavItem { Label = "My stipends", Icon = "card", Controller = "MyStipends", ActiveControllers = new[] { "MyStipends" } });
        }

        var vm = new SidebarVM
        {
            FullName = user?.FullName ?? "",
            Role = role,
            Items = items,
            CurrentController = ViewContext.RouteData.Values["controller"]?.ToString() ?? ""
        };
        return View(vm);
    }
}

public class NotificationBellViewComponent : ViewComponent
{
    private readonly AppDbContext _db;

    public NotificationBellViewComponent(AppDbContext db) => _db = db;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var id = UserClaimsPrincipal.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        int unread = id == null ? 0 : await _db.Notifications.CountAsync(n => n.UserId == id && !n.IsRead);
        return View(unread);
    }
}
