/*
 * @description 定义 Java SysProfileController 的个人资料编辑与密码修改请求。
 * @author GPT-6
 * @date 2026-11-29 22:55:00
 */
namespace CarMonit.Application.Configuration;

/// <summary>个人资料可编辑字段；目标用户始终由认证主体确定。</summary>
public sealed class SysUserProfileUpdate
{
    /// <summary>用户昵称；null 表示不修改，空字符串遵循 Java Mapper 的忽略规则。</summary>
    public string? NickName { get; set; }
    /// <summary>邮箱；null 表示不修改，空字符串允许清空。</summary>
    public string? Email { get; set; }
    /// <summary>手机号码；null 表示不修改，空字符串允许清空。</summary>
    public string? Phonenumber { get; set; }
    /// <summary>性别代码；null 表示不修改。</summary>
    public string? Sex { get; set; }
}

/// <summary>个人资料页面的密码修改参数。</summary>
public sealed class SysUserProfilePasswordChange
{
    /// <summary>当前密码；只用于 BCrypt 校验，不得记录或回传。</summary>
    public string OldPassword { get; set; } = "";
    /// <summary>新密码；只用于校验与 BCrypt 编码，不得记录或回传。</summary>
    public string NewPassword { get; set; } = "";
}
