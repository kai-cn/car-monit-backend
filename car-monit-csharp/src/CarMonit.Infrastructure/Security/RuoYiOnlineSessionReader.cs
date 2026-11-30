/*
 * @description 安全读取 Fastjson LoginUser 所需在线会话字段，并忽略类型元数据和未知属性。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Text.Json;
using CarMonit.Domain.Monitoring;

namespace CarMonit.Infrastructure.Security;

/// <summary>在线用户会话 JSON 解析器。</summary>
public static class RuoYiOnlineSessionReader
{
    /// <summary>把 Redis login_tokens:{uuid} Fastjson JSON 映射到 Java SysUserOnline。</summary>
    /// <param name="json">Redis 中原始会话 JSON。</param>
    /// <param name="expectedUuid">Redis key 后缀 UUID。</param>
    /// <param name="now">当前时间。</param>
    /// <param name="result">映射成功的在线用户数据。</param>
    /// <returns>会话 UUID、用户、有效期均合法时 true。</returns>
    public static bool TryRead(
        string json,
        string expectedUuid,
        DateTimeOffset now,
        out SysUserOnline? result)
    {
        result = null;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !TryGetString(root, "token", out var token) ||
                !string.Equals(token, expectedUuid, StringComparison.OrdinalIgnoreCase) ||
                !root.TryGetProperty("user", out var user) ||
                user.ValueKind != JsonValueKind.Object ||
                !TryGetString(user, "userName", out var userName) ||
                !TryGetInt64(root, "expireTime", out var expireTime) ||
                expireTime <= now.ToUnixTimeMilliseconds())
            {
                return false;
            }

            var status = GetOptionalString(user, "status");
            var delFlag = GetOptionalString(user, "delFlag");
            if ((!string.IsNullOrWhiteSpace(status) && status != "0") ||
                (!string.IsNullOrWhiteSpace(delFlag) && delFlag == "2"))
            {
                return false;
            }

            var deptName = user.TryGetProperty("dept", out var department) &&
                           department.ValueKind == JsonValueKind.Object
                ? GetOptionalString(department, "deptName")
                : null;

            result = new SysUserOnline
            {
                TokenId = expectedUuid,
                SessionId = GetOptionalString(root, "sessionId"),
                UserName = userName,
                Ipaddr = GetOptionalString(root, "ipaddr"),
                LoginLocation = GetOptionalString(root, "loginLocation"),
                Browser = GetOptionalString(root, "browser"),
                Os = GetOptionalString(root, "os"),
                LoginTime = TryGetInt64(root, "loginTime", out var loginTime) ? loginTime : 0L,
                DeptName = deptName
            };
            return true;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    private static string? GetOptionalString(JsonElement element, string name) =>
        TryGetString(element, name, out var value) ? value : null;

    private static bool TryGetString(JsonElement element, string name, out string value)
    {
        value = "";
        if (!element.TryGetProperty(name, out var property)) return false;
        value = property.ValueKind switch
        {
            JsonValueKind.String => property.GetString() ?? "",
            JsonValueKind.Number => property.GetRawText(),
            _ => ""
        };
        return !string.IsNullOrWhiteSpace(value);
    }

    private static bool TryGetInt64(JsonElement element, string name, out long value)
    {
        value = 0L;
        if (!element.TryGetProperty(name, out var property)) return false;
        if (property.ValueKind == JsonValueKind.Number) return property.TryGetInt64(out value);
        return property.ValueKind == JsonValueKind.String &&
               long.TryParse(property.GetString(), System.Globalization.CultureInfo.InvariantCulture, out value);
    }
}
