/**
 * @description 定义 RuoYi 表格分页响应，供后台管理列表复用。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
namespace CarMonit.Domain.Contracts;

/// <summary>
/// 保持 Java TableDataInfo 的 total、rows、code、msg 结构。
/// </summary>
public sealed class TableDataInfo
{
    /// <summary>匹配查询条件的总记录数。</summary>
    /// <value>总数可能是封顶估算值，需以 API 端返回为准。</value>
    public long Total { get; set; }

    /// <summary>当前页记录。</summary>
    /// <value>允许为 null，以兼容旧响应。</value>
    public IReadOnlyList<object?>? Rows { get; set; }

    /// <summary>业务状态码。</summary>
    /// <value>成功通常为 200。</value>
    public int Code { get; set; }

    /// <summary>面向调用方的响应消息。</summary>
    /// <value>无消息时为 null。</value>
    public string? Msg { get; set; }

    /// <summary>将强类型行列表转换为兼容 RuoYi 的分页响应。</summary>
    /// <typeparam name="T">当前页记录类型。</typeparam>
    /// <param name="rows">当前页记录，不可为 null。</param>
    /// <param name="total">满足查询条件的记录总数。</param>
    /// <returns>包含 rows 和 total 的分页响应。</returns>
    /// <exception cref="ArgumentNullException">当 rows 为 null 时抛出。</exception>
    public static TableDataInfo From<T>(IReadOnlyList<T> rows, long total)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return new TableDataInfo { Rows = rows.Cast<object?>().ToArray(), Total = total };
    }
}
