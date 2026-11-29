using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>按 Java CarWarningRuleMapper.xml 的匹配方式生成参数化 SQL 条件。</summary>
public static class CarWarningRuleSqlBuilder
{
    /// <summary>生成规则列表/COUNT 共用的筛选条件。</summary>
    /// <param name="query">预警规则查询条件。</param>
    /// <returns>固定 FROM、WHERE 和参数字典。</returns>
    public static CarWarningRuleSqlParts Build(CarWarningRuleQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);

        Exact(where, parameters, "t.id", "id", query.Id);
        Like(where, parameters, "t.rule_name", "ruleName", query.RuleName);
        Exact(where, parameters, "t.notice_range_id", "noticeRangeId", query.NoticeRangeId);
        Like(where, parameters, "t.notice_range_anme", "noticeRangeAnme", query.NoticeRangeAnme);
        Exact(where, parameters, "t.notice", "notice", query.Notice);
        Exact(where, parameters, "t.notice_type", "noticeType", query.NoticeType);
        Exact(where, parameters, "t.notice_user_id", "noticeUserId", query.NoticeUserId);
        Like(where, parameters, "t.notice_user_name", "noticeUserName", query.NoticeUserName);
        Exact(where, parameters, "t.org_id", "orgId", query.OrgId);
        Like(where, parameters, "t.org_name", "orgName", query.OrgName);
        Exact(where, parameters, "t.back_col1", "backCol1", query.BackCol1);
        Exact(where, parameters, "t.back_col2", "backCol2", query.BackCol2);
        Exact(where, parameters, "t.status", "status", query.Status);
        Exact(where, parameters, "t.sort", "sort", query.Sort);
        Exact(where, parameters, "t.eps_id", "epsId", query.EpsId);
        Exact(where, parameters, "t.tenant_id", "tenantId", query.TenantId);
        Exact(where, parameters, "t.create_by", "createBy", query.CreateBy);

        if (!string.IsNullOrWhiteSpace(query.ApplyTime1))
        {
            where.Add("t.create_time >= STR_TO_DATE(@applyTime1, '%Y-%m-%d')");
            parameters["@applyTime1"] = query.ApplyTime1.Trim();
        }

        if (!string.IsNullOrWhiteSpace(query.ApplyTime2))
        {
            where.Add("t.create_time < DATE_ADD(STR_TO_DATE(@applyTime2, '%Y-%m-%d'), INTERVAL 1 DAY)");
            parameters["@applyTime2"] = query.ApplyTime2.Trim();
        }

        return new CarWarningRuleSqlParts(
            "FROM car_warning_rule t",
            "WHERE " + string.Join(" AND ", where),
            parameters);
    }

    private static void Exact(
        ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text)) return;
        where.Add($"{column} = @{name}");
        parameters[$"@{name}"] = value is string stringValue ? stringValue.Trim() : value;
    }

    private static void Like(
        ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        where.Add($"{column} LIKE CONCAT('%', @{name}, '%')");
        parameters[$"@{name}"] = value.Trim();
    }
}

/// <summary>预警规则 SQL 的可复用片段。</summary>
public sealed record CarWarningRuleSqlParts(
    string FromSql, string WhereSql, IReadOnlyDictionary<string, object?> Parameters);
