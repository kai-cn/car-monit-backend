/*
 * @description 基于 Java SysUserMapper/SysMenuMapper 读取登录用户、角色与菜单权限。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies System.Data.Common
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Security;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>移植 Java UserDetailsServiceImpl 的 MySQL 登录身份仓储。</summary>
/// <param name="connectionFactory">后台业务 MySQL 连接工厂。</param>
public sealed class RuoYiLoginUserRepository(IDbConnectionFactory connectionFactory)
    : IRuoYiLoginUserRepository
{
    private const string AllRouterMenusSql = """
        SELECT menu_id, parent_id, menu_name, order_num, path, component, is_frame,
               is_cache, menu_type, visible, icon
        FROM sys_menu
        WHERE menu_type IN ('M', 'C') AND status = '0'
        ORDER BY parent_id, order_num
        """;

    private const string UserRouterMenusSql = """
        SELECT DISTINCT m.menu_id, m.parent_id, m.menu_name, m.order_num, m.path,
               m.component, m.is_frame, m.is_cache, m.menu_type, m.visible, m.icon
        FROM sys_menu m
        LEFT JOIN sys_role_menu rm ON m.menu_id = rm.menu_id
        LEFT JOIN sys_user_role ur ON rm.role_id = ur.role_id
        LEFT JOIN sys_role ro ON ur.role_id = ro.role_id
        LEFT JOIN sys_user u ON ur.user_id = u.user_id
        WHERE u.user_id = @userId
          AND m.menu_type IN ('M', 'C')
          AND m.status = '0'
          AND ro.status = '0'
        ORDER BY m.parent_id, m.order_num
        """;

    private const string UserSql = """
        SELECT
            u.user_id, u.user_no, u.dept_id, u.user_name, u.nick_name, u.email, u.avatar,
            u.phonenumber, u.password, u.sex, u.status, u.del_flag, u.login_ip, u.login_date,
            u.create_by, u.create_time, u.update_by, u.update_time, u.remark, u.user_type,
            u.cert_entity_id, u.cert_id, COALESCE(u.buss_id, u.user_name) AS buss_id,
            u.buss_name, u.eps_name, COALESCE(d.tenant_id, -1) AS tenant_id,
            d.sub_code, d.parent_id, d.dept_name, d.order_num, d.leader,
            d.status AS dept_status, d2.dept_name AS tenant_name, u.image_id
        FROM sys_user u
        LEFT JOIN sys_dept d ON u.dept_id = d.dept_id
        LEFT JOIN sys_dept d2 ON d.tenant_id = d2.dept_id
        WHERE u.user_name = @username
        LIMIT 1
        """;

    private const string RolesSql = """
        SELECT r.role_id, r.role_name, r.role_key, r.role_sort, r.data_scope, r.status, r.del_flag
        FROM sys_role r
        INNER JOIN sys_user_role ur ON r.role_id = ur.role_id
        WHERE ur.user_id = @userId
          AND r.del_flag = '0'
        ORDER BY r.role_sort, r.role_id
        """;

    private const string PermissionsSql = """
        SELECT DISTINCT m.perms
        FROM sys_menu m
        LEFT JOIN sys_role_menu rm ON m.menu_id = rm.menu_id
        LEFT JOIN sys_user_role ur ON rm.role_id = ur.role_id
        LEFT JOIN sys_role r ON r.role_id = ur.role_id
        WHERE m.status = '0'
          AND r.status = '0'
          AND ur.user_id = @userId
          AND m.perms IS NOT NULL
          AND m.perms <> ''
        """;

    /// <inheritdoc/>
    public async Task<RuoYiLoginUserRecord?> FindByUserNameAsync(
        string username, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);

        await using var userCommand = connection.CreateCommand();
        userCommand.CommandText = UserSql;
        AddParameter(userCommand, "@username", username);
        await using var reader = await userCommand.ExecuteReaderAsync(cancellationToken)
            .ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var userId = ReadRequiredString(reader, "user_id");
        var userName = ReadRequiredString(reader, "user_name");
        var passwordHash = ReadRequiredString(reader, "password");
        var status = ReadOptionalString(reader, "status") ?? "0";
        var deleteFlag = ReadOptionalString(reader, "del_flag") ?? "0";
        var user = BuildUserProperties(reader);
        await reader.DisposeAsync().ConfigureAwait(false);

        var roles = await ReadRolesAsync(connection, userId, cancellationToken).ConfigureAwait(false);
        var permissions = await ReadPermissionsAsync(connection, userId, cancellationToken)
            .ConfigureAwait(false);

        if (string.Equals(userId, "1", StringComparison.Ordinal))
        {
            // Java SysUser.isAdmin() 以用户主键 1 作为超级管理员判定。
            permissions.Add("*:*:*");
            if (!roles.Any(role => role.RoleKey == "admin"))
            {
                roles.Add(new RuoYiLoginRoleRecord("1", "超级管理员", "admin", "1", "1", "0", "0"));
            }
        }

        user["admin"] = string.Equals(userId, "1", StringComparison.Ordinal);
        user["roles"] = roles.Select(ToRoleJson).ToArray();
        return new RuoYiLoginUserRecord(
            userId, userName, passwordHash, status, deleteFlag,
            roles, permissions, user);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<RuoYiMenuRecord>> GetRouterMenusAsync(
        string userId, CancellationToken cancellationToken = default)
    {
        if (!long.TryParse(userId, NumberStyles.None, CultureInfo.InvariantCulture, out var numericUserId))
            return [];

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = numericUserId == 1 ? AllRouterMenusSql : UserRouterMenusSql;
        if (numericUserId != 1) AddParameter(command, "@userId", numericUserId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var menus = new List<RuoYiMenuRecord>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            menus.Add(new RuoYiMenuRecord(
                ReadLong(reader, "menu_id"),
                ReadLong(reader, "parent_id"),
                ReadOptionalString(reader, "menu_name") ?? "",
                ReadOptionalString(reader, "order_num") ?? "",
                ReadOptionalString(reader, "path") ?? "",
                ReadOptionalString(reader, "component"),
                ReadOptionalString(reader, "is_frame") ?? "1",
                ReadOptionalString(reader, "is_cache") ?? "0",
                ReadOptionalString(reader, "menu_type") ?? "",
                ReadOptionalString(reader, "visible") ?? "0",
                ReadOptionalString(reader, "icon")));
        }
        return menus;
    }

    private static long ReadLong(DbDataReader reader, string column)
    {
        var value = ReadValue(reader, column);
        return long.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) ? result : 0L;
    }

    private static async Task<List<RuoYiLoginRoleRecord>> ReadRolesAsync(
        DbConnection connection, string userId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = RolesSql;
        AddParameter(command, "@userId", userId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var roles = new List<RuoYiLoginRoleRecord>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            roles.Add(new RuoYiLoginRoleRecord(
                ReadRequiredString(reader, "role_id"),
                ReadOptionalString(reader, "role_name") ?? "",
                ReadOptionalString(reader, "role_key") ?? "",
                ReadOptionalString(reader, "role_sort") ?? "0",
                ReadOptionalString(reader, "data_scope") ?? "1",
                ReadOptionalString(reader, "status") ?? "0",
                ReadOptionalString(reader, "del_flag") ?? "0"));
        }
        return roles;
    }

    private static async Task<HashSet<string>> ReadPermissionsAsync(
        DbConnection connection, string userId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = PermissionsSql;
        AddParameter(command, "@userId", userId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var permissions = new HashSet<string>(StringComparer.Ordinal);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var permission = ReadOptionalString(reader, "perms");
            if (!string.IsNullOrWhiteSpace(permission))
            {
                foreach (var item in permission.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    permissions.Add(item);
                }
            }
        }
        return permissions;
    }

    private static Dictionary<string, object?> BuildUserProperties(DbDataReader reader)
    {
        var user = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["@type"] = "com.ruoyi.common.core.domain.entity.SysUser"
        };
        var mappings = new (string Column, string Property)[]
        {
            ("user_id", "userId"), ("user_no", "userNo"), ("dept_id", "deptId"),
            ("user_name", "userName"), ("nick_name", "nickName"), ("email", "email"),
            ("avatar", "avatar"), ("phonenumber", "phonenumber"), ("password", "password"),
            ("sex", "sex"), ("status", "status"), ("del_flag", "delFlag"),
            ("login_ip", "loginIp"), ("login_date", "loginDate"), ("create_by", "createBy"),
            ("create_time", "createTime"), ("update_by", "updateBy"), ("update_time", "updateTime"),
            ("remark", "remark"), ("user_type", "userType"), ("cert_entity_id", "certEntityId"),
            ("cert_id", "certId"), ("buss_id", "bussId"), ("buss_name", "bussName"),
            ("eps_name", "epsName"), ("tenant_id", "tenantId"), ("sub_code", "subCode"),
            ("tenant_name", "tenantName"), ("image_id", "imageId")
        };

        foreach (var (column, property) in mappings)
        {
            user[property] = ReadValue(reader, column);
        }

        user["dept"] = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["@type"] = "com.ruoyi.common.core.domain.entity.SysDept",
            ["deptId"] = ReadValue(reader, "dept_id"),
            ["parentId"] = ReadValue(reader, "parent_id"),
            ["deptName"] = ReadValue(reader, "dept_name"),
            ["orderNum"] = ReadValue(reader, "order_num"),
            ["leader"] = ReadValue(reader, "leader"),
            ["status"] = ReadValue(reader, "dept_status")
        };
        return user;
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

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static string ReadRequiredString(DbDataReader reader, string column) =>
        ReadOptionalString(reader, column)
        ?? throw new InvalidOperationException($"登录查询字段 {column} 为空。");

    private static string? ReadOptionalString(DbDataReader reader, string column)
    {
        var value = ReadValue(reader, column);
        return value is null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    private static object? ReadValue(DbDataReader reader, string column)
    {
        var value = reader[column];
        if (value is DBNull) return null;
        if (value is DateTime dateTime)
        {
            var utc = dateTime.Kind == DateTimeKind.Utc
                ? dateTime
                : DateTime.SpecifyKind(dateTime, DateTimeKind.Local).ToUniversalTime();
            return new DateTimeOffset(utc).ToUnixTimeMilliseconds();
        }
        return value;
    }
}
