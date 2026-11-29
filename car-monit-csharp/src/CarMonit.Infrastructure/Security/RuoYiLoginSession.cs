/*
 * @description 从 Java Fastjson LoginUser JSON 中安全提取身份、权限与滑动过期信息。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CarMonit.Application.Security;

namespace CarMonit.Infrastructure.Security;

/// <summary>从 Java Fastjson 登录会话提取的最小身份上下文。</summary>
public sealed record RuoYiLoginSession(
    string SessionUuid,
    string UserId,
    string UserName,
    string? NickName,
    string? DepartmentId,
    string? TenantId,
    string? EpsId,
    IReadOnlyList<RuoYiLoginRoleRecord> RoleAssignments,
    IReadOnlySet<string> Permissions,
    long ExpireTimeUnixMs,
    long LoginTimeUnixMs)
{
    /// <summary>当前用户拥有的角色权限标识集合。</summary>
    public IReadOnlySet<string> Roles => RoleAssignments
        .Select(role => role.RoleKey)
        .ToHashSet(StringComparer.Ordinal);
}

/// <summary>Fastjson LoginUser 最小解析器与滑动续期序列化工具。</summary>
public static class RuoYiLoginSessionReader
{
    private static readonly JsonSerializerOptions PreserveFastJsonShape = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>解析并验证 Redis 会话 JSON；忽略 Fastjson @type 元数据和未知字段。</summary>
    /// <param name="json">Redis login_tokens:{uuid} 原始 JSON。</param>
    /// <param name="expectedUuid">JWT login_user_key 中的 UUID。</param>
    /// <param name="now">当前时间。</param>
    /// <param name="session">验证成功后输出的会话。</param>
    /// <returns>会话内容、UUID、用户状态和过期时间均有效时 true。</returns>
    public static bool TryRead(string json, string expectedUuid, DateTimeOffset now, out RuoYiLoginSession? session)
    {
        session = null;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !TryReadString(root, "token", out var storedToken) ||
                !string.Equals(storedToken, expectedUuid, StringComparison.OrdinalIgnoreCase) ||
                !root.TryGetProperty("user", out var user) || user.ValueKind != JsonValueKind.Object ||
                !TryReadLong(root, "expireTime", out var expireTime) ||
                expireTime <= now.ToUnixTimeMilliseconds() ||
                !TryReadString(user, "userId", out var userId) ||
                !TryReadString(user, "userName", out var userName))
                return false;

            var status = ReadOptionalString(user, "status");
            var delFlag = ReadOptionalString(user, "delFlag");
            if ((!string.IsNullOrEmpty(status) && status != "0") || delFlag == "2") return false;

            var roleAssignments = new List<RuoYiLoginRoleRecord>();
            if (user.TryGetProperty("roles", out var userRoles) && userRoles.ValueKind == JsonValueKind.Array)
            {
                foreach (var role in userRoles.EnumerateArray())
                {
                    if (role.ValueKind != JsonValueKind.Object ||
                        !TryReadString(role, "roleId", out var roleId) ||
                        !TryReadString(role, "roleKey", out var roleKey))
                    {
                        continue;
                    }

                    roleAssignments.Add(new RuoYiLoginRoleRecord(
                        roleId,
                        ReadOptionalString(role, "roleName") ?? "",
                        roleKey,
                        ReadOptionalString(role, "roleSort") ?? "",
                        ReadOptionalString(role, "dataScope") ?? "5",
                        ReadOptionalString(role, "status") ?? "0",
                        ReadOptionalString(role, "delFlag") ?? "0"));
                }
            }

            var permissions = new HashSet<string>(StringComparer.Ordinal);
            if (root.TryGetProperty("permissions", out var array) && array.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in array.EnumerateArray())
                    if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                        permissions.Add(item.GetString()!);
            }

            var loginTime = TryReadLong(root, "loginTime", out var storedLoginTime) ? storedLoginTime : 0L;
            session = new RuoYiLoginSession(expectedUuid, userId, userName,
                ReadOptionalString(user, "nickName"),
                ReadOptionalString(user, "deptId"),
                ReadOptionalString(user, "tenantId"),
                ReadOptionalString(user, "epsId"),
                roleAssignments, permissions, expireTime, loginTime);
            return true;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>只更新 loginTime/expireTime 并保留根节点、嵌套节点及 @type 元数据。</summary>
    /// <param name="oldJson">Redis 原始 Fastjson JSON。</param>
    /// <param name="now">续期时间。</param>
    /// <param name="expireMinutes">与 Java token.expireTime 一致的分钟数。</param>
    /// <param name="updatedJson">续期后的完整 JSON。</param>
    /// <param name="newExpireUnixMs">新过期时间的 Unix 毫秒值。</param>
    /// <returns>成功生成新的会话 JSON 时 true。</returns>
    public static bool TryCreateRefreshedJson(
        string oldJson, DateTimeOffset now, int expireMinutes,
        out string updatedJson, out long newExpireUnixMs)
    {
        updatedJson = "";
        newExpireUnixMs = 0L;
        if (expireMinutes <= 0) return false;
        try
        {
            if (JsonNode.Parse(oldJson) is not JsonObject root) return false;
            root["loginTime"] = now.ToUnixTimeMilliseconds();
            newExpireUnixMs = now.AddMinutes(expireMinutes).ToUnixTimeMilliseconds();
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
        if (!element.TryGetProperty(name, out var property)) return false;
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
        value = 0L;
        if (!element.TryGetProperty(name, out var property)) return false;
        if (property.ValueKind == JsonValueKind.Number) return property.TryGetInt64(out value);
        return property.ValueKind == JsonValueKind.String &&
               long.TryParse(property.GetString(), out value);
    }
}
