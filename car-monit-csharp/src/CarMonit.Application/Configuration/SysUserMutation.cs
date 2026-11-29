/*
 * @description 定义 Java SysUserController 新增/编辑、状态和密码重置请求。
 * @author GPT-6
 * @date 2026-11-29 20:50:00
 */
using System.ComponentModel.DataAnnotations;

namespace CarMonit.Application.Configuration;

/// <summary>用户资料新增/编辑请求；初始密码仅允许新增使用。</summary>
public sealed class SysUserMutation
{
    /// <summary>用户主键；新增时忽略，编辑时必填。</summary>
    public long? UserId { get; set; }
    /// <summary>用户编号。</summary>
    public long? UserNo { get; set; }
    /// <summary>所属部门主键；保存时由服务端重算业务名称和租户。</summary>
    public long? DeptId { get; set; }
    /// <summary>登录账号。</summary>
    public string? UserName { get; set; }
    /// <summary>用户昵称。</summary>
    public string? NickName { get; set; }
    /// <summary>邮箱地址。</summary>
    public string? Email { get; set; }
    /// <summary>头像地址。</summary>
    public string? Avatar { get; set; }
    /// <summary>联系电话。</summary>
    public string? Phonenumber { get; set; }
    /// <summary>性别代码。</summary>
    public string? Sex { get; set; }
    /// <summary>初始密码；只在新增请求中读取，数据库仅保存 BCrypt 散列。</summary>
    public string? Password { get; set; }
    /// <summary>账号状态：0 正常、1 停用。</summary>
    public string? Status { get; set; }
    /// <summary>用户类型：1 机构用户、2 专家、3 供应商。</summary>
    public string? UserType { get; set; }
    /// <summary>CA 证书实体标识。</summary>
    public string? CertEntityId { get; set; }
    /// <summary>CA 证书编号。</summary>
    public string? CertId { get; set; }
    /// <summary>业务对象 ID。</summary>
    public string? BussId { get; set; }
    /// <summary>业务对象名称；提供 DeptId 时由部门主数据覆盖。</summary>
    public string? BussName { get; set; }
    /// <summary>单位名称。</summary>
    public string? EpsName { get; set; }
    /// <summary>所属租户/单位 ID；提供 DeptId 时以部门主数据为准。</summary>
    public long? TenantId { get; set; }
    /// <summary>签名图片文件 ID。</summary>
    public string? ImageId { get; set; }
    /// <summary>用户备注。</summary>
    public string? Remark { get; set; }
    /// <summary>用户角色 ID 集合；编辑时按此集合替换原关联。</summary>
    public IReadOnlyList<long>? RoleIds { get; set; } = [];
    /// <summary>用户岗位 ID 集合；编辑时按此集合替换原关联。</summary>
    public IReadOnlyList<long>? PostIds { get; set; } = [];
}

/// <summary>切换用户启用/停用状态的请求。</summary>
public sealed class SysUserStatusChange
{
    /// <summary>用户主键。</summary>
    [Range(1, long.MaxValue)]
    public long UserId { get; set; }
    /// <summary>账号状态：0 正常、1 停用。</summary>
    [Required]
    public string Status { get; set; } = "0";
}

/// <summary>重置用户密码的请求。</summary>
public sealed class SysUserPasswordReset
{
    /// <summary>用户主键。</summary>
    [Range(1, long.MaxValue)]
    public long UserId { get; set; }
    /// <summary>新密码；不会写入日志或响应。</summary>
    [Required]
    public string Password { get; set; } = "";
}
