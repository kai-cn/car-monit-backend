using System.Text.RegularExpressions;

namespace CarMonit.Domain.Contracts;

/// <summary>RuoYi page query model. Never execute GetOrderBy without allow-list validation.</summary>
public sealed class PageDomain
{
    private string _isAsc = "asc";
    public int? PageNum { get; set; }
    public int? PageSize { get; set; }
    public string? OrderByColumn { get; set; }
    public string IsAsc
    {
        get => _isAsc;
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
                _isAsc = value switch { "ascending" => "asc", "descending" => "desc", _ => value };
        }
    }
    public bool? Reasonable { get; set; } = true;

    public string GetOrderBy() => string.IsNullOrWhiteSpace(OrderByColumn)
        ? string.Empty
        : $"{ToSnakeCase(OrderByColumn)} {IsAsc}";

    public bool TryBuildSafeOrderBy(IReadOnlySet<string> allowedColumns, out string orderBy)
    {
        orderBy = string.Empty;
        if (string.IsNullOrWhiteSpace(OrderByColumn)) return true;
        var column = ToSnakeCase(OrderByColumn);
        var direction = IsAsc.ToLowerInvariant();
        if (!allowedColumns.Contains(column) || (direction != "asc" && direction != "desc"))
            return false;
        orderBy = $"{column} {direction}";
        return true;
    }

    public static string ToSnakeCase(string value) =>
        Regex.Replace(value, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
}
