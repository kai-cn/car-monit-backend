/*
 * @description 参数化构建 Java SysNoticeMapper.selectNoticeList 查询条件。
 * @author GPT-6
 * @date 2026-11-29 22:30:00
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>通知公告列表 SQL WHERE 片段及 DbParameter 值集合。</summary>
public sealed record SysNoticeSqlParts(string WhereClause, IReadOnlyDictionary<string, object> Parameters);

/// <summary>按 Java MyBatis 条件顺序生成固定列 SQL 过滤表达式。</summary>
public static class SysNoticeSqlBuilder
{
    /// <summary>构造查询条件；租户过滤会同时包含公共租户 100。</summary>
    public static SysNoticeSqlParts BuildWhere(SysNoticeQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var conditions = new List<string>();
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        AddLike(conditions, values, "t.notice_title", "@noticeTitle", query.NoticeTitle);
        AddEqual(conditions, values, "t.notice_type", "@noticeType", query.NoticeType);
        if (query.CreateBy is not null)
        {
            conditions.Add("t.create_by = @createBy");
            values.Add("@createBy", query.CreateBy);
        }
        AddEqual(conditions, values, "t.status", "@status", query.Status);
        AddEqual(conditions, values, "t.buss_id", "@bussId", query.BussId);
        AddLike(conditions, values, "t.buss_name", "@bussName", query.BussName);
        if (query.TenantId.HasValue)
        {
            conditions.Add("(t.tenant_id = @tenantId OR t.tenant_id = 100)");
            values.Add("@tenantId", query.TenantId.Value);
        }
        AddExactNonEmpty(conditions, values, "t.notice_content", "@noticeContent", query.NoticeContent);
        return new SysNoticeSqlParts(
            conditions.Count == 0 ? "" : " WHERE " + string.Join(" AND ", conditions),
            values);
    }

    private static void AddLike(
        ICollection<string> conditions, IDictionary<string, object> values,
        string column, string parameter, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        conditions.Add($"{column} LIKE CONCAT('%', {parameter}, '%')");
        values.Add(parameter, value);
    }

    private static void AddEqual(
        ICollection<string> conditions, IDictionary<string, object> values,
        string column, string parameter, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        conditions.Add($"{column} = {parameter}");
        values.Add(parameter, value);
    }

    private static void AddExactNonEmpty(
        ICollection<string> conditions, IDictionary<string, object> values,
        string column, string parameter, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        conditions.Add($"{column} = {parameter}");
        values.Add(parameter, value);
    }
}
