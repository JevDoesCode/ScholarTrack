using System.Net;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using ScholarTrack.Models;

namespace ScholarTrack.Helpers;

/// <summary>Small HTML helpers for icons, avatars and the status pills used on every screen.</summary>
public static class Ui
{
    private static readonly Dictionary<string, string> Icons = new()
    {
        ["grid"] = "<rect x=\"3\" y=\"3\" width=\"7\" height=\"7\" rx=\"1\"/><rect x=\"14\" y=\"3\" width=\"7\" height=\"7\" rx=\"1\"/><rect x=\"14\" y=\"14\" width=\"7\" height=\"7\" rx=\"1\"/><rect x=\"3\" y=\"14\" width=\"7\" height=\"7\" rx=\"1\"/>",
        ["file"] = "<path d=\"M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z\"/><path d=\"M14 2v6h6\"/>",
        ["users"] = "<path d=\"M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2\"/><circle cx=\"9\" cy=\"7\" r=\"4\"/><path d=\"M23 21v-2a4 4 0 0 0-3-3.87\"/><path d=\"M16 3.13a4 4 0 0 1 0 7.75\"/>",
        ["card"] = "<rect x=\"2\" y=\"5\" width=\"20\" height=\"14\" rx=\"2\"/><path d=\"M2 10h20\"/>",
        ["sliders"] = "<path d=\"M4 21v-7M4 10V3M12 21v-9M12 8V3M20 21v-5M20 12V3M1 14h6M9 8h6M17 16h6\"/>",
        ["user"] = "<path d=\"M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2\"/><circle cx=\"12\" cy=\"7\" r=\"4\"/>",
        ["bell"] = "<path d=\"M18 8a6 6 0 0 0-12 0c0 7-3 9-3 9h18s-3-2-3-9\"/><path d=\"M13.7 21a2 2 0 0 1-3.4 0\"/>",
        ["list"] = "<path d=\"M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01\"/>",
        ["shield"] = "<path d=\"M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z\"/><path d=\"M9 12l2 2 4-4\"/>",
        ["calc"] = "<rect x=\"4\" y=\"2\" width=\"16\" height=\"20\" rx=\"2\"/><path d=\"M8 6h8M8 10h.01M12 10h.01M16 10h.01M8 14h.01M12 14h.01M16 14h.01M8 18h.01M12 18h.01M16 18h.01\"/>",
        ["check"] = "<path d=\"M20 6 9 17l-5-5\"/>",
        ["clock"] = "<circle cx=\"12\" cy=\"12\" r=\"10\"/><path d=\"M12 6v6l4 2\"/>",
        ["lock"] = "<rect x=\"3\" y=\"11\" width=\"18\" height=\"11\" rx=\"2\"/><path d=\"M7 11V7a5 5 0 0 1 10 0v4\"/>",
        ["alert"] = "<path d=\"M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z\"/><path d=\"M12 9v4M12 17h.01\"/>",
        ["upload"] = "<path d=\"M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4\"/><path d=\"M17 8l-5-5-5 5M12 3v12\"/>",
        ["search"] = "<circle cx=\"11\" cy=\"11\" r=\"8\"/><path d=\"m21 21-4.3-4.3\"/>",
        ["megaphone"] = "<path d=\"M3 11v2a1 1 0 0 0 1 1h2l5 4V6L6 10H4a1 1 0 0 0-1 1z\"/><path d=\"M15 9a4 4 0 0 1 0 6M18 6a8 8 0 0 1 0 12\"/>",
        ["send"] = "<path d=\"m22 2-7 20-4-9-9-4z\"/><path d=\"M22 2 11 13\"/>",
        ["pencil"] = "<path d=\"M17 3a2.8 2.8 0 0 1 4 4L7.5 20.5 2 22l1.5-5.5z\"/>",
        ["trash"] = "<path d=\"M3 6h18M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2m3 0v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6\"/>",
        ["cap"] = "<path d=\"M22 10 12 5 2 10l10 5z\"/><path d=\"M6 12v5c3 2 9 2 12 0v-5\"/>",
        ["logout"] = "<path d=\"M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9\"/>",
        ["plus"] = "<path d=\"M12 5v14M5 12h14\"/>",
        ["x"] = "<path d=\"M18 6 6 18M6 6l12 12\"/>",
        ["arrow"] = "<path d=\"M5 12h14M12 5l7 7-7 7\"/>",
        ["dollar"] = "<path d=\"M12 2v20M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6\"/>",
        ["eye"] = "<path d=\"M1 12s4-8 11-8 11 8 11 8-4 8-11 8S1 12 1 12z\"/><circle cx=\"12\" cy=\"12\" r=\"3\"/>",
        ["database"] = "<ellipse cx=\"12\" cy=\"5\" rx=\"9\" ry=\"3\"/><path d=\"M21 12c0 1.7-4 3-9 3s-9-1.3-9-3M3 5v14c0 1.7 4 3 9 3s9-1.3 9-3V5\"/>",
    };

    private static string Enc(string? s) => WebUtility.HtmlEncode(s ?? "");

    public static IHtmlContent Icon(this IHtmlHelper html, string name, int size = 18)
    {
        Icons.TryGetValue(name, out var path);
        return new HtmlString(
            $"<svg class=\"ic\" width=\"{size}\" height=\"{size}\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" " +
            $"stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\">{path}</svg>");
    }

    public static IHtmlContent Avatar(this IHtmlHelper html, string? name, string css = "")
        => new HtmlString($"<span class=\"avatar {css}\">{Enc(Fmt.Initials(name))}</span>");

    private static IHtmlContent Pill(IHtmlHelper html, string css, string icon, string text)
    {
        var ic = icon.Length == 0 ? "" : html.Icon(icon, 12).ToString();
        return new HtmlString($"<span class=\"pill {css}\">{ic}{Enc(text)}</span>");
    }

    public static IHtmlContent StatusBadge(this IHtmlHelper html, string? status) => status switch
    {
        AppStatus.Draft => Pill(html, "pill-dashed", "", "Draft"),
        AppStatus.Submitted => Pill(html, "", "", "Submitted"),
        AppStatus.UnderReview => Pill(html, "pill-soft", "clock", "Under Review"),
        AppStatus.NeedsRevision => Pill(html, "", "pencil", "Needs Revision"),
        AppStatus.Approved => Pill(html, "pill-solid", "check", "Approved"),
        AppStatus.Rejected => Pill(html, "pill-gray", "x", "Rejected"),
        _ => Pill(html, "", "", status ?? "")
    };

    public static IHtmlContent EligibilityBadge(this IHtmlHelper html, bool isEligible, bool evaluated = true)
    {
        if (!evaluated) return Pill(html, "pill-dashed", "", "Not checked yet");
        return isEligible ? Pill(html, "", "check", "Eligible") : Pill(html, "pill-bold", "alert", "Ineligible");
    }

    public static IHtmlContent StandingBadge(this IHtmlHelper html, string? standing) => standing switch
    {
        Standings.Good => Pill(html, "pill-lime", "check", "Good Standing"),
        Standings.Warning => Pill(html, "pill-gray", "alert", "Warning"),
        Standings.Probation => Pill(html, "", "alert", "Probation"),
        Standings.Terminated => Pill(html, "pill-solid", "x", "Terminated"),
        _ => Pill(html, "pill-dashed", "", "No grades yet")
    };

    public static IHtmlContent PayBadge(this IHtmlHelper html, string? status) => status switch
    {
        PayStatus.Released => Pill(html, "pill-solid", "check", "Released"),
        PayStatus.Claimed => Pill(html, "pill-solid", "check", "Claimed"),
        PayStatus.Pending => Pill(html, "", "clock", "Pending"),
        PayStatus.OnHold => Pill(html, "", "lock", "On Hold"),
        PayStatus.Returned => Pill(html, "pill-gray", "x", "Returned"),
        _ => Pill(html, "pill-dashed", "", "—")
    };

    public static IHtmlContent BillBadge(this IHtmlHelper html, string? status) => status == BillStatus.Paid
        ? Pill(html, "pill-solid", "check", "Paid")
        : Pill(html, "", "alert", "Unpaid");

    public static IHtmlContent RoleBadge(this IHtmlHelper html, string? role) => role switch
    {
        RoleNames.Admin => Pill(html, "pill-solid", "", "Admin"),
        RoleNames.Evaluator => Pill(html, "pill-lime", "", "Evaluator"),
        _ => Pill(html, "", "", role ?? "Student")
    };
}
