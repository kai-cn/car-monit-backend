/*
 * @description 定义 Java SysUserMapper.selectUserList 的管理列表筛选参数。
 * @author GPT-6
 * @date 2026-11-29 21:00:00
 */
namespace CarMonit.Application.Configuration;

/// <summary>用户列表查询参数；DataScope 不接受客户端输入，由 Controller 从 JWT 角色声明生成。</summary>
public sealed class SysUserQuery
{
    /// <summary>用户主键精确筛选。</summary>
    public long? UserId { get; set; }
    /// <summary>用户编号精确筛选。</summary>
    public long? UserNo { get; set; }
    /// <summary>登录账号包含筛选。</summary>
    public string? UserName { get; set; }
    /// <summary>账号状态精确筛选。</summary>
    public string? Status { get; set; }
    /// <summary>手机号包含筛选。</summary>
    public string? Phonenumber { get; set; }
    /// <summary>创建日期起点；Java Mapper 按日期而不按时分秒比较。</summary>
    public DateTime? BeginTime { get; set; }
    /// <summary>创建日期终点；Java Mapper 按日期而不按时分秒比较。</summary>
    public DateTime? EndTime { get; set; }
    /// <summary>部门主键筛选；同时包括该部门的后代部门。</summary>
    public long? DeptId { get; set; }
    /// <summary>用户类型精确筛选。</summary>
    public string? UserType { get; set; }
    /// <summary>CA 证书实体标识精确筛选。</summary>
    public string? CertEntityId { get; set; }
    /// <summary>CA 证书编号精确筛选。</summary>
    public string? CertId { get; set; }
    /// <summary>业务对象 ID 精确筛选。</summary>
    public string? BussId { get; set; }
    /// <summary>业务对象名称包含筛选。</summary>
    public string? BussName { get; set; }
    /// <summary>单位名称包含筛选。</summary>
    public string? EpsName { get; set; }
    /// <summary>所属租户 ID 精确筛选。</summary>
    public long? TenantId { get; set; }
    /// <summary>角色权限编码筛选，要求用户拥有该有效角色。</summary>
    public string? RoleCode { get; set; }
    /// <summary>用户昵称包含筛选。</summary>
    public string? QueryNickName { get; set; }
    /// <summary>从列表中排除的用户主键。</summary>
    public long? ExcludeId { get; set; }
}
