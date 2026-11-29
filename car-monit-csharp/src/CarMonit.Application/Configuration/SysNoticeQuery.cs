/*
 * @description 定义 Java SysNoticeMapper.selectNoticeList 对应的查询筛选字段。
 * @author GPT-6
 * @date 2026-11-29 22:30:00
 */
namespace CarMonit.Application.Configuration;

/// <summary>通知公告列表筛选条件；租户筛选由 Mapper 语义决定。</summary>
public sealed class SysNoticeQuery
{
    /// <summary>公告标题包含筛选。</summary>
    public string? NoticeTitle { get; set; }
    /// <summary>公告类型精确筛选。</summary>
    public string? NoticeType { get; set; }
    /// <summary>创建人用户 ID 精确筛选。</summary>
    public string? CreateBy { get; set; }
    /// <summary>公告状态精确筛选。</summary>
    public string? Status { get; set; }
    /// <summary>业务对象 ID 精确筛选。</summary>
    public string? BussId { get; set; }
    /// <summary>业务对象名称包含筛选。</summary>
    public string? BussName { get; set; }
    /// <summary>租户 ID 筛选；结果同时包括 tenant_id=100 的公共公告。</summary>
    public long? TenantId { get; set; }
    /// <summary>公告内容精确筛选，用于业务消息去重。</summary>
    public string? NoticeContent { get; set; }
}
