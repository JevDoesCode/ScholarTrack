using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace ScholarTrack.Helpers;

public class PagedList<T>
{
    public List<T> Items { get; init; } = new();
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public int Total { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));

    public static async Task<PagedList<T>> CreateAsync(IQueryable<T> query, int page, int pageSize)
    {
        int total = await query.CountAsync();
        int pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(Math.Max(1, page), pages);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedList<T> { Items = items, Page = page, PageSize = pageSize, Total = total };
    }
}

/// <summary>Everything the shared _Pager partial needs to draw Previous / Next links.</summary>
public class PagerModel
{
    public int Page { get; init; }
    public int TotalPages { get; init; }
    public int Total { get; init; }
    public int Shown { get; init; }
    public string Action { get; init; } = "Index";
    public string Controller { get; init; } = "";
    public RouteValueDictionary Route { get; init; } = new();

    public static PagerModel From<T>(PagedList<T> list, string controller, string action, object? routeValues = null)
        => new()
        {
            Page = list.Page,
            TotalPages = list.TotalPages,
            Total = list.Total,
            Shown = list.Items.Count,
            Controller = controller,
            Action = action,
            Route = routeValues == null ? new RouteValueDictionary() : new RouteValueDictionary(routeValues)
        };
}
