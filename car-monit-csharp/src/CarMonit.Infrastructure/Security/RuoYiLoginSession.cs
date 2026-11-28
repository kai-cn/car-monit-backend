/*
 * @description 从 Java Fastjson LoginUser JSON 中安全提取身份、权限与滑动过期信息。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace CarMonit.Infrastructure.Security;

/// <summary>从 Java Fastjson 登录会话中读取的最小用户上下文。</summary>
/// <param name="SessionUuid">登录会话 UUID。</param>
/// <param name="UserId">Java SysUser.userId 字符串。</param>
/// <param name="UserName">Java SysUser.userName。</param>
/// <param name="NickName">Java SysUser.nickName。</param>
/// <param name="DepartmentId">Java SysUser.deptId。</param>
/// <param name="TenantId">Java SysUser.tenantId。</param>
/// <param name="EpsId">Java 扩展单位 ID。</param>
/// <param name="Permissions">Java LoginUser.permissions 菜单权限集合。</param>
/// <param name="ExpireTimeUnixMs">会话过期时间（Unix 毫秒）。</param>
/// <param name="LoginTimeUnixMs">会话登录时间（Unix 毫秒）。</param>
public sealed record RuoYiLoginSession(
    string SessionUuid,
    string UserId,
    string UserName,
    string? NickName,
    string? DepartmentId,
    string? TenantId,
    string? EpsId,
    IReadOnlySet<string> Permissions,
    long ExpireTimeUnixMs,
    long LoginTimeUnixMs);

/// <summary>Fastjson LoginUser 的最小解析/滑动续期工具。</summary>
public static class RuoYiLoginSessionReader
{
    private static readonly JsonSerializerOptions PreserveFastJsonShape = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    /// <summary>解析并验证原始会话 JSON；忽略 Fastjson 的 @type 元数据与其他未知字段。</summary>
    /// <param name="json">Redis 中 login_tokens:{uuid} 的原始 JSON。</param>
    /// <param name="expectedUuid">JWT login_user_key 中的 UUID。</param>
    /// <param name="now">当前时间。</param>
    /// <param name="session">验证通过后输出的最小会话。</param>
    /// <returns>会话 JSON、UUID、用户状态和过期时间均有效时 true。</returns>
    public static bool TryRead(
        string json,
        string expectedUuid,
        DateTimeOffset now,
        out RuoYiLoginSession? session)
    {
        session = null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !TryReadString(root, "token", out var storedToken) ||
                !string.Equals(storedToken, expectedUuid, StringComparison.OrdinalIgnoreCase) ||
                !root.TryGetProperty("user", out var user) ||
                user.ValueKind != JsonValueKind.Object ||
                !TryReadLong(root, "expireTime", out var expireTime) ||
                expireTime <= now.ToUnixTimeMilliseconds())
            {
                return false;
            }

            if (!TryReadString(user, "userId", out var userId) ||
                !TryReadString(user, "userName", out var userName))
            {
                return false;
            }

            var status = ReadOptionalString(user, "status");
            var delFlag = ReadOptionalString(user, "delFlag");
            if ((!string.IsNullOrEmpty(status) && status != "0") ||
                (!string.IsNullOrEmpty(delFlag) && delFlag != "0"))
            {
                return false;
            }

            var permissions = new HashSet<string>(StringComparer.Ordinal);
            if (root.TryGetProperty("permissions", out var permissionArray) &&
                permissionArray.ValueKind == JsonValueKind.Array)
            {
                foreach (var permission in permissionArray.EnumerateArray())
                {
                    if (permission.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(permission.GetString()))
                    {
                        permissions.Add(permission.GetString()!);
                    }
                }
            }

            var loginTime = TryReadLong(root, "loginTime", out var storedLoginTime)
                ? storedLoginTime
                : 0L;

            session = new RuoYiLoginSession(
                expectedUuid,
                userId,
                userName,
                ReadOptionalString(user, "nickName"),
                ReadOptionalString(user, "deptId"),
                ReadOptionalString(user, "tenantId"),
                ReadOptionalString(user, "epsId"),
                permissions,
                expireTime,
                loginTime);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>只更新 Java LoginUser 的 loginTime/expireTime，并保留 @type 和所有未知字段。</summary>
    /// <param name="oldJson">Redis 原始 Fastjson JSON。</param>
    /// <param name="now">续期时间。</param>
    /// <param name="expireMinutes">与 Java token.expireTime 一致的分钟数。</param>
    /// <param name="updatedJson">保留原结构的新 JSON。</param>
    /// <param name="newExpireUnixMs">新过期时间毫秒值。</param>
    /// <returns>JSON 是对象且续期字段可写时 true。</returns>
    public static bool TryCreateRefreshedJson(
        string oldJson,
        DateTimeOffset now,
        int expireMinutes,
        out string updatedJson,
        out long newExpireUnixMs)
    {
        updatedJson = "";
        newExpireUnixMs = 0;
        if (expireMinutes <= 0)
        {
            return false;
        }

        try
        {
            if (JsonNode.Parse(oldJson) is not JsonObject root)
            {
                return false;
            }

            var loginUnixMs = now.ToUnixTimeMilliseconds();
            newExpireUnixMs = now.AddMinutes(expireMinutes).ToUnixTimeMilliseconds();
            root["loginTime"] = loginUnixMs;
            root["expireTime"] = newExpireUnixMs;
            updatedJson = root.ToJsonString(PreserveFastJsonShape);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryReadString(JsonElement element, string name, out string value)
    {
        value = "";
        if (!element.TryGetProperty(name, out var property))
        {
            return false;
        }

        value = property.ValueKind switch
        {
            JsonValueKind.String => property.GetString() ?? "",
            JsonValueKind.Number => property.GetRawText(),
            _ => ""
        };
        return !string.IsNullOrWhiteSpace(value);
    }

    private static string? ReadOptionalString(JsonElement element, string name) =>
        TryReadString(element, name, out var value) ? value : null;

    private static bool TryReadLong(JsonElement element, string name, out long value)
    {
        value = 0;
        if (!element.TryGetProperty(name, out var property))
        {
            return false;
        }

        if (property.ValueKind == JsonValueKind.Number)
        {
            return property.TryGetInt64(out value);
        }

        return property.ValueKind == JsonValueKind.String &&
               long.TryParse(property.GetString(), out value);
    }
}
