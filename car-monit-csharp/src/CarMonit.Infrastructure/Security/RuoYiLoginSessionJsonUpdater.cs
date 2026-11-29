/*
 * @description 更新 Java Fastjson LoginUser 的角色和权限快照，同时保留 @type、未知字段和时间字段。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CarMonit.Application.Security;

namespace CarMonit.Infrastructure.Security;

/// <summary>对 Redis LoginUser 原始 JSON 应用最新用户、角色和权限快照的纯函数工具。</summary>
public static class RuoYiLoginSessionJsonUpdater
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>合并最新用户属性、角色和权限到已有 LoginUser JSON。</summary>
    /// <param name="oldJson">Redis 中的原始 Fastjson JSON。</param>
    /// <param name="user">从 sys_user/sys_dept 重新读取的用户属性。</param>
    /// <param name="roles">从 sys_role/sys_user_role 重新读取的有效角色信息。</param>
    /// <param name="permissions">从 sys_menu 重新计算的权限标识集合。</param>
    /// <param name="updatedJson">保留 Fastjson 类型元数据后的新 JSON。</param>
    /// <returns>根节点和嵌套 user 节点为 JSON 对象时 true。</returns>
    public static bool TryUpdate(
        string oldJson,
        IReadOnlyDictionary<string, object?> user,
        IReadOnlyList<RuoYiLoginRoleRecord> roles,
        IReadOnlySet<string> permissions,
        out string updatedJson)
    {
        updatedJson = "";
        try
        {
            if (JsonNode.Parse(oldJson) is not JsonObject root ||
                root["user"] is not JsonObject currentUser)
            {
                return false;
            }

            foreach (var (name, value) in user)
            {
                if (string.Equals(name, "roles", StringComparison.Ordinal))
                {
                    continue;
                }

                currentUser[name] = JsonSerializer.SerializeToNode(value, Options);
            }

            currentUser["roles"] = JsonSerializer.SerializeToNode(
                roles.Select(ToRoleJson).ToArray(), Options);
            root["permissions"] = JsonSerializer.SerializeToNode(
                permissions.OrderBy(value => value, StringComparer.Ordinal).ToArray(), Options);
            updatedJson = root.ToJsonString(Options);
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

    private static Dictionary<string, object?> ToRoleJson(RuoYiLoginRoleRecord role) =>
        new(StringComparer.Ordinal)
        {
            ["@type"] = "com.ruoyi.common.core.domain.entity.SysRole",
            ["roleId"] = long.TryParse(role.RoleId, out var id) ? id : role.RoleId,
            ["roleName"] = role.RoleName,
            ["roleKey"] = role.RoleKey,
            ["roleSort"] = role.RoleSort,
            ["dataScope"] = role.DataScope,
            ["status"] = role.Status,
            ["delFlag"] = role.DeleteFlag
        };
}
