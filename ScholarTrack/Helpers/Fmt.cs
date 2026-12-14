using System.Globalization;

namespace ScholarTrack.Helpers;

public static class Fmt
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Peso(decimal v) => "₱" + v.ToString("N2", Inv);
    public static string PesoShort(decimal v) => "₱" + v.ToString("N0", Inv);
    public static string Gwa(decimal v) => v.ToString("0.00", Inv);
    public static string Gwa(decimal? v) => v == null ? "—" : v.Value.ToString("0.00", Inv);

    private static DateTime Local(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime();

    public static string ShortDate(DateTime? d) => d == null ? "—" : Local(d.Value).ToString("MMM d", Inv);
    public static string LongDate(DateTime? d) => d == null ? "—" : Local(d.Value).ToString("MMM d, yyyy", Inv);
    public static string Stamp(DateTime? d) => d == null ? "—" : Local(d.Value).ToString("MMM d, h:mm tt", Inv);

    public static string Ago(DateTime utc)
    {
        var span = DateTime.UtcNow - DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        if (span.TotalSeconds < 60) return "just now";
        if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes} min ago";
        if (span.TotalHours < 24) return $"{(int)span.TotalHours} hour{((int)span.TotalHours == 1 ? "" : "s")} ago";
        if (span.TotalDays < 2) return "yesterday";
        if (span.TotalDays < 30) return $"{(int)span.TotalDays} days ago";
        return ShortDate(utc);
    }

    public static string Initials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "?";
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 1) return parts[0][..1].ToUpperInvariant();
        return (parts[0][..1] + parts[^1][..1]).ToUpperInvariant();
    }

    public static string FirstName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "there";
        return name.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
    }

    public static string Size(long bytes)
    {
        if (bytes < 1024) return bytes + " B";
        if (bytes < 1024 * 1024) return (bytes / 1024d).ToString("0.#", Inv) + " KB";
        return (bytes / 1024d / 1024d).ToString("0.#", Inv) + " MB";
    }

    /// <summary>Position (0-100) of a GWA on the 1.00 to 5.00 scale.</summary>
    public static string ScalePct(decimal gwa)
    {
        var pct = (double)((gwa - 1m) / 4m * 100m);
        if (pct < 0) pct = 0;
        if (pct > 100) pct = 100;
        return pct.ToString("0.##", Inv);
    }

    /// <summary>Bar width for a GWA (shorter bar means a worse GWA).</summary>
    public static string BarPct(decimal gwa)
    {
        var pct = (double)((5m - gwa) / 4m * 100m);
        if (pct < 4) pct = 4;
        if (pct > 100) pct = 100;
        return pct.ToString("0.##", Inv);
    }

    public static string Num(decimal v) => v.ToString("0.##", Inv);
}
