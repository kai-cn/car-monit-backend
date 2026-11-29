/*
 * @description 定义 Java SysUpgradeInfoMapper.selectSysUpgradeInfoList 的查询字段。
 * @author GPT-6
 * @date 2026-11-29 23:35:00
 */
namespace CarMonit.Application.Configuration;

/// <summary>系统升级记录筛选条件；列表租户范围由 Controller 用已验证会话覆盖。</summary>
public sealed class SysUpgradeInfoQuery
{
    /// <summary>升级记录 UUID。</summary>
    public string? Id { get; set; }
    /// <summary>版本号精确筛选。</summary>
    public string? Ver { get; set; }
    /// <summary>升级说明精确筛选，与 Java Mapper 保持相同语义。</summary>
    public string? Info { get; set; }
    /// <summary>备用字段精确筛选。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>创建单位/科室 ID。</summary>
    public long? EpsId { get; set; }
    /// <summary>租户 ID；由认证会话决定，不采信列表请求体。</summary>
    public long? TenantId { get; set; }
    /// <summary>创建者用户 ID。</summary>
    public long? CreateBy { get; set; }
}
