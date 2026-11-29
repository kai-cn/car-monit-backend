/*
 * @description 映射 Java SysUser 列表响应的脱敏用户字段及部门关联。
 * @author GPT-6
 * @date 2026-11-29 21:00:00
 */
using System.Text.Json.Serialization;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>对应 Java SysUser；列表响应显式排除 password 和 salt 等认证凭据。</summary>
public sealed class SysUser
{
    /// <summary>用户主键。</summary>
    /// <value>sys_user.user_id。</value>
    public long? UserId { get; set; }
    /// <summary>用户编号。</summary>
    /// <value>允许为空，来源于 sys_user.user_no。</value>
    public long? UserNo { get; set; }
    /// <summary>所属部门主键。</summary>
    /// <value>关联 sys_dept.dept_id。</value>
    public long? DeptId { get; set; }
    /// <summary>登录账号。</summary>
    /// <value>登录名，不包含密码。</value>
    public string? UserName { get; set; }
    /// <summary>用户昵称。</summary>
    /// <value>用于后台用户列表显示。</value>
    public string? NickName { get; set; }
    /// <summary>用户邮箱。</summary>
    /// <value>允许为空。</value>
    public string? Email { get; set; }
    /// <summary>头像地址。</summary>
    /// <value>允许为空。</value>
    public string? Avatar { get; set; }
    /// <summary>手机号码。</summary>
    /// <value>允许为空。</value>
    public string? Phonenumber { get; set; }
    /// <summary>性别代码：0 男、1 女、2 未知。</summary>
    /// <value>兼容 Java String 字段。</value>
    public string? Sex { get; set; }
    /// <summary>账号状态：0 正常、1 停用。</summary>
    /// <value>兼容 Java String 字段。</value>
    public string? Status { get; set; }
    /// <summary>逻辑删除标志。</summary>
    /// <value>有效记录为 0；Java 用户软删除写入 1。</value>
    public string? DelFlag { get; set; }
    /// <summary>最后登录 IP。</summary>
    /// <value>属于个人信息，接口调用方仍需遵循系统权限规则。</value>
    public string? LoginIp { get; set; }
    /// <summary>最后登录时间。</summary>
    /// <value>对外 JSON 使用 Java 毫秒时间戳。</value>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? LoginDate { get; set; }
    /// <summary>创建人登录名。</summary>
    /// <value>用户记录创建操作人。</value>
    public string? CreateBy { get; set; }
    /// <summary>创建时间。</summary>
    /// <value>对外 JSON 使用 Java 毫秒时间戳。</value>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }
    /// <summary>用户备注。</summary>
    /// <value>允许为空。</value>
    public string? Remark { get; set; }
    /// <summary>用户类型：1 机构用户、2 专家、3 供应商。</summary>
    /// <value>用户列表接口目前仅返回类型 1。</value>
    public string? UserType { get; set; }
    /// <summary>CA 证书实体标识。</summary>
    /// <value>允许为空。</value>
    public string? CertEntityId { get; set; }
    /// <summary>CA 证书编号。</summary>
    /// <value>允许为空。</value>
    public string? CertId { get; set; }
    /// <summary>业务对象 ID。</summary>
    /// <value>Mapper 对空值使用 userName 回退。</value>
    public string? BussId { get; set; }
    /// <summary>业务对象名称。</summary>
    /// <value>允许为空。</value>
    public string? BussName { get; set; }
    /// <summary>单位名称。</summary>
    /// <value>来自 sys_user.eps_name。</value>
    public string? EpsName { get; set; }
    /// <summary>所属租户/单位 ID。</summary>
    /// <value>没有所属部门或租户时兼容 Java 的 -1。</value>
    public long? TenantId { get; set; }
    /// <summary>所属租户/单位名称。</summary>
    /// <value>通过用户部门的 tenant_id 关联部门名称。</value>
    public string? TenantName { get; set; }
    /// <summary>所属部门的机构编码。</summary>
    /// <value>来自 sys_dept.sub_code。</value>
    public string? SubCode { get; set; }
    /// <summary>用户所属部门简要对象。</summary>
    /// <value>列表 Mapper 返回部门为空时为 null。</value>
    public SysDept? Dept { get; set; }
    /// <summary>用户签名图片文件 ID。</summary>
    /// <value>来自 sys_user.image_id。</value>
    public string? ImageId { get; set; }

    /// <summary>部门显示名称，兼容部分 Java 前端列表绑定。</summary>
    /// <value>由 Dept.deptName 派生。</value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DeptName { get; set; }
}
