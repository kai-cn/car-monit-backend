/*
 * @description 使用参数化 ADO.NET SQL 迁移 Java SysMenuMapper 的菜单读取与角色授权选中项。
 * @author GPT-6
 * @date 2026-11-29 22:05:00
 * @dependencies System.Data.Common、MySqlConnector
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>后台 MySQL sys_menu 与 sys_role_menu 菜单读取仓储。</summary>
/// <param name="connectionFactory">后台业务库连接工厂；不访问流量事实表。</param>
public sealed class SysMenuRepository(IDbConnectionFactory connectionFactory) : ISysMenuRepository
{
    private const string Columns = """
        menu_id, menu_name, parent_id, order_num, path, component, is_frame, is_cache,
        menu_type, visible, status, IFNULL(perms, '') AS perms, icon, create_time
        """;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysMenu>> QueryAsync(
        SysMenuQuery query, long userId, CancellationToken cancellationToken = default)
    {
        var parts = SysMenuSqlBuilder.BuildList(query, userId);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = parts.CommandText;
        AddParameters(command, parts.Parameters);
        return await ReadMenusAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<SysMenu?> FindByIdAsync(long menuId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_menu WHERE menu_id=@menuId";
        AddParameter(command, "@menuId", menuId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<long>> FindMenuIdsByRoleAsync(
        long roleId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        bool strict;
        await using (var roleCommand = connection.CreateCommand())
        {
            roleCommand.CommandText = "SELECT menu_check_strictly FROM sys_role WHERE role_id=@roleId";
            AddParameter(roleCommand, "@roleId", roleId);
            var value = await roleCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if (value is null || value is DBNull) return [];
            strict = Convert.ToInt32(value, CultureInfo.InvariantCulture) != 0;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = strict
            ? """
                SELECT m.menu_id
                FROM sys_menu m
                LEFT JOIN sys_role_menu rm ON m.menu_id = rm.menu_id
                WHERE rm.role_id = @roleId
                  AND m.menu_id NOT IN (
                    SELECT child.parent_id
                    FROM sys_menu child
                    INNER JOIN sys_role_menu selected ON child.menu_id = selected.menu_id
                    WHERE selected.role_id = @roleId
                  )
                ORDER BY m.parent_id, m.order_num
                """
            : """
                SELECT m.menu_id
                FROM sys_menu m
                LEFT JOIN sys_role_menu rm ON m.menu_id = rm.menu_id
                WHERE rm.role_id = @roleId
                ORDER BY m.parent_id, m.order_num
                """;
        AddParameter(command, "@roleId", roleId);
        var ids = new List<long>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            ids.Add(Convert.ToInt64(reader["menu_id"], CultureInfo.InvariantCulture));
        return ids;
    }

    private static async Task<IReadOnlyList<SysMenu>> ReadMenusAsync(
        DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<SysMenu>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            rows.Add(Map(reader));
        return rows;
    }

    private static SysMenu Map(DbDataReader reader) => new()
    {
        MenuId = Convert.ToInt64(reader["menu_id"], CultureInfo.InvariantCulture),
        MenuName = ReadString(reader, "menu_name") ?? "",
        ParentId = Convert.ToInt64(reader["parent_id"], CultureInfo.InvariantCulture),
        OrderNum = ReadString(reader, "order_num") ?? "0",
        Path = ReadString(reader, "path"),
        Component = ReadString(reader, "component"),
        IsFrame = ReadString(reader, "is_frame") ?? "1",
        IsCache = ReadString(reader, "is_cache") ?? "0",
        MenuType = ReadString(reader, "menu_type") ?? "M",
        Visible = ReadString(reader, "visible") ?? "0",
        Status = ReadString(reader, "status") ?? "0",
        Perms = ReadString(reader, "perms") ?? "",
        Icon = ReadString(reader, "icon"),
        CreateTime = ReadDateTime(reader, "create_time")
    };

    private static string? ReadString(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToString(reader[column], CultureInfo.InvariantCulture);

    private static DateTime? ReadDateTime(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToDateTime(reader[column], CultureInfo.InvariantCulture);

    private static void AddParameters(DbCommand command, IReadOnlyDictionary<string, object> values)
    {
        foreach (var pair in values) AddParameter(command, pair.Key, pair.Value);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
