/**
 * @description 保留 RuoYi 分页参数，并为动态排序提供列白名单防护。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Text.RegularExpressions;

namespace CarMonit.Domain.Contracts;

/// <summary>
/// RuoYi 分页查询参数；数据库排序必须经过 allow-list 校验。
/// </summary>
public sealed class PageDomain
{
    private string _isAsc = "asc";

    /// <summary>页码，采用从 1 开始的页号。</summary>
    /// <value>未提供时由 API 决定默认值。</value>
    public int? PageNum { get; set; }

    /// <summary>每页记录数。</summary>
    /// <value>实际最大值由目标 API 的配置决定。</value>
    public int? PageSize { get; set; }

    /// <summary>调用方请求的排序属性名。</summary>
    /// <value>为空时不追加排序语句。</value>
    public string? OrderByColumn { get; set; }

    /// <summary>排序方向，兼容前端 ascending/descending 别名。</summary>
    /// <value>默认 asc；赋值为空时保持原值。</value>
    public string IsAsc
    {
        get => _isAsc;
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                _isAsc = value switch
                {
                    "ascending" => "asc",
                    "descending" => "desc",
                    _ => value
                };
            }
        }
    }

    /// <summary>是否对不合理页码进行修正。</summary>
    /// <value>默认 true。</value>
    public bool? Reasonable { get; set; } = true;

    /// <summary>生成与 Java PageDomain 相同形式的排序文本。</summary>
    /// <returns>snake_case 列名和方向；为空排序时返回空字符串。</returns>
    /// <remarks>副作用：无。返回值仅供兼容展示，不可未经白名单验证直接拼接到 SQL。</remarks>
    public string GetOrderBy() => string.IsNullOrWhiteSpace(OrderByColumn)
        ? string.Empty
        : $"{ToSnakeCase(OrderByColumn)} {IsAsc}";

    /// <summary>校验排序列并生成可用于 SQL 的排序片段。</summary>
    /// <param name="allowedColumns">服务端允许的 snake_case 列名集合，不可为 null。</param>
    /// <param name="orderBy">验证通过后生成的排序片段；失败或未指定列时为空。</param>
    /// <returns>列和方向均在白名单内时为 true。</returns>
    /// <exception cref="ArgumentNullException">当 allowedColumns 为 null 时抛出。</exception>
    public bool TryBuildSafeOrderBy(IReadOnlySet<string> allowedColumns, out string orderBy)
    {
        ArgumentNullException.ThrowIfNull(allowedColumns);
        orderBy = string.Empty;
        if (string.IsNullOrWhiteSpace(OrderByColumn))
        {
            return true;
        }

        var column = ToSnakeCase(OrderByColumn);
        var direction = IsAsc.ToLowerInvariant();
        if (!allowedColumns.Contains(column) || (direction != "asc" && direction != "desc"))
        {
            return false;
        }

        orderBy = $"{column} {direction}";
        return true;
    }

    /// <summary>把 PascalCase/camelCase 属性名转换为 snake_case。</summary>
    /// <param name="value">非空属性名。</param>
    /// <returns>转换后的 snake_case 名称。</returns>
    /// <exception cref="ArgumentNullException">当 value 为 null 时抛出。</exception>
    public static string ToSnakeCase(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Regex.Replace(value, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
    }
}
