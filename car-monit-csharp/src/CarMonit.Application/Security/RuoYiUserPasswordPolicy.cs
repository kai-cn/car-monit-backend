/*
 * @description 精确迁移 Java CommonUtil.checkPassword 的用户新增/重置密码强度规则。
 * @author GPT-6
 * @date 2026-11-29 20:50:00
 */
using System.Text.RegularExpressions;

namespace CarMonit.Application.Security;

/// <summary>RuoYi 项目用户管理密码策略；与登录时的旧密码兼容性分离。</summary>
public static partial class RuoYiUserPasswordPolicy
{
    private static readonly Regex PasswordRegex = new(
        @"^(?=[\s\S]*[A-Z])(?=[\s\S]*[a-z])(?=[\s\S]*[0-9])(?=[\s\S]*[^A-Za-z0-9_])[^_]{8,20}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>判断密码是否符合 Java CommonUtil.checkPassword 的 8-20 位复杂度。</summary>
    /// <param name="password">用户输入的原始密码，不先 Trim。</param>
    /// <returns>仅当密码含大小写字母、数字和至少一个 Java 正则定义的非单词字符、长度为 8-20 且不含下划线时返回 true。</returns>
    public static bool IsValid(string? password) =>
        !string.IsNullOrEmpty(password) && PasswordRegex.IsMatch(password);
}
