/*
 * @description 固定补缴统计报表 UNION 源 SQL，并将 Java Mapper 的状态口径作为可执行契约。
 * @author GPT-6
 * @date 2026-11-29
 */

namespace CarMonit.Infrastructure.Persistence;

/// <summary>
/// 构造跨 Mapper 统计报表共用的 FROM 子查询。
/// </summary>
/// <remarks>
/// Java CarAduitFreeMapper.xml 的 PCIncomeStatics/incomeDetailList 都只读取 status='0' 的处理明细，
/// 但 car_confim_free 只要求 del_flag='0'。两个来源不能使用相同的 status 条件。
/// </remarks>
public static class ReplenishmentStatisticsSqlBuilder
{
    /// <summary>生成 Java incomeDetailList 的 UNION ALL 源表。</summary>
    /// <returns>具有 x 别名且包含 Java 同等逻辑删除/处理状态条件的固定 SQL。</returns>
    public static string BuildIncomeDetailsFromSql() =>
        "FROM (" +
        "SELECT a.org_id,d.dept_name AS org_name,a.car_no,a.amount,a.create_time,a.del_flag " +
        "FROM car_aduit_free a LEFT JOIN sys_dept d ON d.dept_id=a.org_id " +
        "WHERE a.del_flag='0' AND a.status='0' " +
        "UNION ALL " +
        "SELECT a.org_id,d.dept_name AS org_name,a.car_no,a.amount,a.create_time,a.del_flag " +
        "FROM car_confim_free a LEFT JOIN sys_dept d ON d.dept_id=a.org_id " +
        "WHERE a.del_flag='0') x";
}
