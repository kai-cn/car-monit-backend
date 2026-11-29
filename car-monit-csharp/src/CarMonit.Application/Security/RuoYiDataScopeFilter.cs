/*
 * @description 表示由 RuoYi DataScopeAspect 计算出的参数化 SQL 条件。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Security;

/// <summary>可直接注入 MySQL 查询参数的部门/用户数据权限过滤结果。</summary>
/// <param name="SqlFragment">前置空格的 AND (...) SQL 片段；空串表示不限制。</param>
/// <param name="Parameters">过滤片段使用的命名参数和值。</param>
public sealed record RuoYiDataScopeFilter(
    string SqlFragment,
    IReadOnlyDictionary<string, object> Parameters);
