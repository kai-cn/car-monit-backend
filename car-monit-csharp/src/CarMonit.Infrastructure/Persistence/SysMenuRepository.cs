/*
 * @description 使用参数化 ADO.NET SQL 迁移 Java SysMenuMapper 的菜单读取、维护和删除约束。
 * @author GPT-6
 * @date 2026-11-29 22:15:00
 * @dependencies System.Data.Common、MySqlConnector
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>后台 MySQL sys_menu 与 sys_role_menu 菜单仓储。</summary>
/// <param name="connectionFactory">后台业务库连接工厂；不访问交通事实表。</param>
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
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = parts.CommandText;
        AddParameters(command, parts.Parameters);
        return await ReadMenusAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<SysMenu?> FindByIdAsync(long menuId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_menu WHERE menu_id=@menuId";
        AddParameter(command, "@menuId", menuId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<SysMenu?> FindByNameAndParentAsync(
        string menuName, long parentId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_menu WHERE menu_name=@menuName AND parent_id=@parentId LIMIT 1";
        AddParameter(command, "@menuName", menuName);
        AddParameter(command, "@parentId", parentId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<long> InsertAsync(SysMenu menu, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(menu);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await LockParentAsync(connection, transaction, menu.ParentId, cancellationToken).ConfigureAwait(false);
            var columns = new List<string>();
            var values = new List<string>();
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;

            if (menu.MenuId is > 0) AddInsert(command, columns, values, "menu_id", "@menuId", menu.MenuId.Value);
            if (menu.ParentId > 0) AddInsert(command, columns, values, "parent_id", "@parentId", menu.ParentId);
            AddInsert(command, columns, values, "menu_name", "@menuName", menu.MenuName);
            AddInsert(command, columns, values, "order_num", "@orderNum", menu.OrderNum);
            AddOptionalInsert(command, columns, values, "path", "@path", menu.Path);
            AddOptionalInsert(command, columns, values, "component", "@component", menu.Component);
            AddOptionalInsert(command, columns, values, "is_frame", "@isFrame", menu.IsFrame);
            AddOptionalInsert(command, columns, values, "is_cache", "@isCache", menu.IsCache);
            AddInsert(command, columns, values, "menu_type", "@menuType", menu.MenuType);
            AddInsert(command, columns, values, "visible", "@visible", menu.Visible);
            AddInsert(command, columns, values, "status", "@status", menu.Status);
            AddOptionalInsert(command, columns, values, "perms", "@perms", menu.Perms);
            AddOptionalInsert(command, columns, values, "icon", "@icon", menu.Icon);
            AddOptionalInsert(command, columns, values, "remark", "@remark", menu.Remark);
            AddOptionalInsert(command, columns, values, "create_by", "@createBy", menu.CreateBy);
            columns.Add("create_time");
            values.Add("sysdate()");
            command.CommandText = $"INSERT INTO sys_menu({string.Join(", ", columns)}) VALUES({string.Join(", ", values)})";
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

            long menuId;
            if (menu.MenuId is > 0)
            {
                menuId = menu.MenuId.Value;
            }
            else
            {
                command.Parameters.Clear();
                command.CommandText = "SELECT LAST_INSERT_ID()";
                var generated = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                menuId = Convert.ToInt64(generated ?? 0L, CultureInfo.InvariantCulture);
            }
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return menuId;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysMenu menu, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(menu);
        if (menu.MenuId is not > 0) throw new ArgumentException("修改菜单必须提供 menuId。", nameof(menu));
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using (var lockCommand = connection.CreateCommand())
            {
                lockCommand.Transaction = transaction;
                lockCommand.CommandText = "SELECT menu_id FROM sys_menu WHERE menu_id=@menuId FOR UPDATE";
                AddParameter(lockCommand, "@menuId", menu.MenuId.Value);
                var found = await lockCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if (found is null || found is DBNull)
                {
                    await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    return false;
                }
            }

            await LockParentAsync(connection, transaction, menu.ParentId, cancellationToken).ConfigureAwait(false);
            var sets = new List<string>();
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            AddUpdate(command, sets, "menu_name", "@menuName", menu.MenuName);
            AddUpdate(command, sets, "parent_id", "@parentId", menu.ParentId);
            AddUpdate(command, sets, "order_num", "@orderNum", menu.OrderNum);
            AddUpdate(command, sets, "path", "@path", menu.Path, skipEmpty: true);
            AddUpdate(command, sets, "component", "@component", menu.Component);
            AddUpdate(command, sets, "is_frame", "@isFrame", menu.IsFrame);
            AddUpdate(command, sets, "is_cache", "@isCache", menu.IsCache);
            AddUpdate(command, sets, "menu_type", "@menuType", menu.MenuType);
            AddUpdate(command, sets, "visible", "@visible", menu.Visible);
            AddUpdate(command, sets, "status", "@status", menu.Status);
            AddUpdate(command, sets, "perms", "@perms", menu.Perms);
            AddUpdate(command, sets, "icon", "@icon", menu.Icon, skipEmpty: true);
            AddUpdate(command, sets, "remark", "@remark", menu.Remark, skipEmpty: true);
            AddUpdate(command, sets, "update_by", "@updateBy", menu.UpdateBy, skipEmpty: true);
            sets.Add("update_time = sysdate()");
            AddParameter(command, "@menuId", menu.MenuId.Value);
            command.CommandText = $"UPDATE sys_menu SET {string.Join(", ", sets)} WHERE menu_id=@menuId";
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<SysMenuDeleteResult> DeleteAsync(long menuId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using (var lockCommand = connection.CreateCommand())
            {
                lockCommand.Transaction = transaction;
                lockCommand.CommandText = "SELECT menu_id FROM sys_menu WHERE menu_id=@menuId FOR UPDATE";
                AddParameter(lockCommand, "@menuId", menuId);
                var found = await lockCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if (found is null || found is DBNull)
                {
                    await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    return SysMenuDeleteResult.NotFound;
                }
            }

            await using (var childCommand = connection.CreateCommand())
            {
                childCommand.Transaction = transaction;
                childCommand.CommandText = "SELECT COUNT(1) FROM sys_menu WHERE parent_id=@menuId";
                AddParameter(childCommand, "@menuId", menuId);
                var childCount = await childCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if (Convert.ToInt64(childCount ?? 0L, CultureInfo.InvariantCulture) > 0)
                {
                    await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    return SysMenuDeleteResult.HasChildren;
                }
            }

            await using (var roleCommand = connection.CreateCommand())
            {
                roleCommand.Transaction = transaction;
                roleCommand.CommandText = "SELECT COUNT(1) FROM sys_role_menu WHERE menu_id=@menuId";
                AddParameter(roleCommand, "@menuId", menuId);
                var roleCount = await roleCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if (Convert.ToInt64(roleCount ?? 0L, CultureInfo.InvariantCulture) > 0)
                {
                    await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    return SysMenuDeleteResult.AssignedToRole;
                }
            }

            await using var deleteCommand = connection.CreateCommand();
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = "DELETE FROM sys_menu WHERE menu_id=@menuId";
            AddParameter(deleteCommand, "@menuId", menuId);
            var affected = await deleteCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return affected > 0 ? SysMenuDeleteResult.Deleted : SysMenuDeleteResult.NotFound;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<long>> FindMenuIdsByRoleAsync(
        long roleId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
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

    private static async Task LockParentAsync(
        DbConnection connection, DbTransaction transaction, long parentId, CancellationToken cancellationToken)
    {
        if (parentId <= 0) return;
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT menu_id FROM sys_menu WHERE menu_id=@parentId FOR UPDATE";
        AddParameter(command, "@parentId", parentId);
        await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void AddInsert(
        DbCommand command, ICollection<string> columns, ICollection<string> values,
        string column, string parameter, object value)
    {
        columns.Add(column);
        values.Add(parameter);
        AddParameter(command, parameter, value);
    }

    private static void AddOptionalInsert(
        DbCommand command, ICollection<string> columns, ICollection<string> values,
        string column, string parameter, string? value)
    {
        if (!string.IsNullOrEmpty(value)) AddInsert(command, columns, values, column, parameter, value);
    }

    private static void AddUpdate(
        DbCommand command, ICollection<string> sets, string column, string parameter, object? value,
        bool skipEmpty = false)
    {
        if (value is null || skipEmpty && value is string text && text.Length == 0) return;
        sets.Add($"{column}={parameter}");
        AddParameter(command, parameter, value);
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

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
