/*
 * @description 使用参数化 ADO.NET SQL 实现 SysRoleMapper，并事务维护角色菜单/部门授权关系。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies System.Data.Common、MySqlConnector
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>后台业务 MySQL 角色仓储。</summary>
/// <param name="connectionFactory">RuoYi 主业务库连接工厂，不连接 GaussDB 流水大表。</param>
public sealed class SysRoleRepository(IDbConnectionFactory connectionFactory) : ISysRoleRepository
{
    private const string Columns = """
        r.role_id, r.role_name, r.role_key, r.role_sort, r.data_scope,
        r.menu_check_strictly, r.dept_check_strictly, r.status, r.del_flag,
        r.create_by, r.create_time, r.update_by, r.update_time, r.remark
        """;
    private const string Joins = """
        FROM sys_role r
        LEFT JOIN sys_user_role ur ON ur.role_id = r.role_id
        LEFT JOIN sys_user u ON u.user_id = ur.user_id
        LEFT JOIN sys_dept d ON u.dept_id = d.dept_id
        """;

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<SysRole> Rows, long Total)> QueryAsync(
        SysRoleQuery query,
        RuoYiDataScopeFilter dataScope,
        int pageNum,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var parts = SysRoleSqlBuilder.Build(query, dataScope);
        var safePage = Math.Max(1, pageNum);
        var safeSize = Math.Clamp(pageSize, 1, 10_000);
        var offset = checked((long)(safePage - 1) * safeSize);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = $"SELECT COUNT(DISTINCT r.role_id) {Joins} {parts.WhereClause}";
        AddParameters(countCommand, parts.Parameters);
        var totalValue = await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        var total = Convert.ToInt64(totalValue ?? 0L, CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT DISTINCT {Columns} {Joins} {parts.WhereClause}
            ORDER BY r.role_sort, r.role_id
            LIMIT @offset, @pageSize
            """;
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@offset", offset);
        AddParameter(command, "@pageSize", safeSize);
        var rows = await ReadRolesAsync(command, cancellationToken).ConfigureAwait(false);
        return (rows, total);
    }

    /// <inheritdoc/>
    public async Task<SysRole?> FindByIdAsync(
        long roleId,
        RuoYiDataScopeFilter dataScope,
        CancellationToken cancellationToken = default)
    {
        var page = await QueryAsync(new SysRoleQuery { RoleId = roleId }, dataScope, 1, 1, cancellationToken)
            .ConfigureAwait(false);
        return page.Rows.FirstOrDefault();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysRole>> FindAllAsync(
        RuoYiDataScopeFilter dataScope,
        CancellationToken cancellationToken = default)
    {
        var page = await QueryAsync(new SysRoleQuery(), dataScope, 1, 10_000, cancellationToken)
            .ConfigureAwait(false);
        if (page.Total > page.Rows.Count)
            throw new InvalidOperationException("角色下拉选项超过 10000 条，必须分页调用。");
        return page.Rows;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysRole>> QueryForExportAsync(
        SysRoleQuery query, RuoYiDataScopeFilter dataScope, int maxRows,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(dataScope);
        var safeMaxRows = Math.Clamp(maxRows, 1, 10_001);
        var parts = SysRoleSqlBuilder.Build(query, dataScope);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT DISTINCT {Columns} {Joins} {parts.WhereClause}
            ORDER BY r.role_sort, r.role_id
            LIMIT @maxRows
            """;
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@maxRows", safeMaxRows);
        return await ReadRolesAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<SysRole?> FindByNameAsync(string roleName, CancellationToken cancellationToken = default) =>
        FindUniqueAsync("role_name", "@roleName", roleName, cancellationToken);

    /// <inheritdoc/>
    public Task<SysRole?> FindByKeyAsync(string roleKey, CancellationToken cancellationToken = default) =>
        FindUniqueAsync("role_key", "@roleKey", roleKey, cancellationToken);

    /// <inheritdoc/>
    public async Task<long> InsertAsync(SysRole role, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            var columns = new List<string>();
            var values = new List<string>();
            if (role.RoleId.HasValue)
            {
                columns.Add("role_id");
                values.Add("@roleId");
                AddParameter(command, "@roleId", role.RoleId.Value);
            }
            AddInsert(command, columns, values, "role_name", "@roleName", role.RoleName);
            AddInsert(command, columns, values, "role_key", "@roleKey", role.RoleKey);
            AddInsert(command, columns, values, "role_sort", "@roleSort", role.RoleSort);
            AddInsert(command, columns, values, "data_scope", "@dataScope", role.DataScope);
            AddInsert(command, columns, values, "menu_check_strictly", "@menuStrict", role.MenuCheckStrictly ? 1 : 0);
            AddInsert(command, columns, values, "dept_check_strictly", "@deptStrict", role.DeptCheckStrictly ? 1 : 0);
            AddInsert(command, columns, values, "status", "@status", role.Status);
            AddInsert(command, columns, values, "del_flag", "@delFlag", "0");
            AddInsert(command, columns, values, "remark", "@remark", DbValue(role.Remark));
            AddInsert(command, columns, values, "create_by", "@createBy", DbValue(role.CreateBy));
            command.CommandText = $"INSERT INTO sys_role ({string.Join(", ", columns)}, create_time) VALUES ({string.Join(", ", values)}, NOW())";
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

            var roleId = role.RoleId ?? await ReadLastInsertIdAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
            await ReplaceJoinRowsAsync(connection, transaction, "sys_role_menu", "menu_id", "menuId",
                roleId, role.MenuIds, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return roleId;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAndReplaceMenusAsync(SysRole role, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        if (!role.RoleId.HasValue || role.RoleId <= 0)
            throw new ArgumentException("修改角色必须提供 roleId。", nameof(role));

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE sys_role
                SET role_name=@roleName, role_key=@roleKey, role_sort=@roleSort,
                    data_scope=@dataScope, menu_check_strictly=@menuStrict,
                    dept_check_strictly=@deptStrict, status=@status, remark=@remark,
                    update_by=@updateBy, update_time=NOW()
                WHERE role_id=@roleId AND del_flag='0'
                """;
            AddParameter(command, "@roleName", role.RoleName);
            AddParameter(command, "@roleKey", role.RoleKey);
            AddParameter(command, "@roleSort", role.RoleSort);
            AddParameter(command, "@dataScope", role.DataScope);
            AddParameter(command, "@menuStrict", role.MenuCheckStrictly ? 1 : 0);
            AddParameter(command, "@deptStrict", role.DeptCheckStrictly ? 1 : 0);
            AddParameter(command, "@status", role.Status);
            AddParameter(command, "@remark", DbValue(role.Remark));
            AddParameter(command, "@updateBy", DbValue(role.UpdateBy));
            AddParameter(command, "@roleId", role.RoleId.Value);
            if (await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 0)
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                return false;
            }

            await DeleteJoinRowsAsync(connection, transaction, "sys_role_menu", role.RoleId.Value, cancellationToken)
                .ConfigureAwait(false);
            await InsertJoinRowsAsync(connection, transaction, "sys_role_menu", "menu_id",
                role.RoleId.Value, role.MenuIds, cancellationToken).ConfigureAwait(false);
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
    public async Task<bool> UpdateDataScopeAsync(
        long roleId, string dataScope, bool strict, IReadOnlyList<long> deptIds,
        string? updateBy, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE sys_role
                SET data_scope=@dataScope, dept_check_strictly=@strict,
                    update_by=@updateBy, update_time=NOW()
                WHERE role_id=@roleId AND del_flag='0'
                """;
            AddParameter(command, "@dataScope", dataScope);
            AddParameter(command, "@strict", strict ? 1 : 0);
            AddParameter(command, "@updateBy", DbValue(updateBy));
            AddParameter(command, "@roleId", roleId);
            if (await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 0)
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                return false;
            }

            await DeleteJoinRowsAsync(connection, transaction, "sys_role_dept", roleId, cancellationToken)
                .ConfigureAwait(false);
            await InsertJoinRowsAsync(connection, transaction, "sys_role_dept", "dept_id",
                roleId, deptIds, cancellationToken).ConfigureAwait(false);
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
    public async Task<bool> UpdateStatusAsync(
        long roleId, string status, string? updateBy, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE sys_role SET status=@status, update_by=@updateBy, update_time=NOW()
            WHERE role_id=@roleId AND del_flag='0'
            """;
        AddParameter(command, "@status", status);
        AddParameter(command, "@updateBy", DbValue(updateBy));
        AddParameter(command, "@roleId", roleId);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteRolesAsync(IReadOnlyList<long> roleIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(roleIds);
        var ids = roleIds.Where(id => id > 0).Distinct().ToArray();
        if (ids.Length == 0) return 0;
        if (ids.Contains(1L))
            throw new SysRoleForbiddenException("不允许删除超级管理员角色。");

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var idParameters = ids.Select((id, index) => new KeyValuePair<string, object>($"@id{index}", id)).ToArray();
            var where = string.Join(", ", idParameters.Select(pair => pair.Key));
            await using (var lockCommand = connection.CreateCommand())
            {
                lockCommand.Transaction = transaction;
                lockCommand.CommandText = $"SELECT role_id FROM sys_role WHERE role_id IN ({where}) AND del_flag='0' FOR UPDATE";
                AddParameters(lockCommand, idParameters.ToDictionary(pair => pair.Key, pair => pair.Value));
                var lockedIds = new List<long>();
                await using var reader = await lockCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    lockedIds.Add(Convert.ToInt64(reader["role_id"], CultureInfo.InvariantCulture));
                await reader.DisposeAsync().ConfigureAwait(false);
                if (lockedIds.Count != ids.Length)
                    throw new KeyNotFoundException("待删除角色不存在或已删除。");
            }

            foreach (var id in ids)
            {
                await using var count = connection.CreateCommand();
                count.Transaction = transaction;
                count.CommandText = "SELECT COUNT(1) FROM sys_user_role WHERE role_id=@roleId";
                AddParameter(count, "@roleId", id);
                var assigned = Convert.ToInt32(await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0,
                    CultureInfo.InvariantCulture);
                if (assigned > 0)
                    throw new SysRoleInUseException($"角色 {id} 已分配用户，不能删除。");
            }

            await using (var delete = connection.CreateCommand())
            {
                delete.Transaction = transaction;
                delete.CommandText = $"DELETE FROM sys_role_menu WHERE role_id IN ({where})";
                AddParameters(delete, idParameters.ToDictionary(pair => pair.Key, pair => pair.Value));
                await delete.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            await using (var delete = connection.CreateCommand())
            {
                delete.Transaction = transaction;
                delete.CommandText = $"DELETE FROM sys_role_dept WHERE role_id IN ({where})";
                AddParameters(delete, idParameters.ToDictionary(pair => pair.Key, pair => pair.Value));
                await delete.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            await using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = $"UPDATE sys_role SET del_flag='2', update_time=NOW() WHERE role_id IN ({where})";
            AddParameters(update, idParameters.ToDictionary(pair => pair.Key, pair => pair.Value));
            var rows = await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return rows;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public Task<int> CountUsersAsync(long roleId, CancellationToken cancellationToken = default) =>
        CountAsync("SELECT COUNT(1) FROM sys_user_role WHERE role_id=@roleId", roleId, cancellationToken);

    /// <inheritdoc/>
    public async Task<bool> ExistsUserRoleAsync(
        long roleId, long userId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(1) FROM sys_user_role WHERE role_id=@roleId AND user_id=@userId";
        AddParameter(command, "@roleId", roleId);
        AddParameter(command, "@userId", userId);
        var count = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt32(count ?? 0, CultureInfo.InvariantCulture) > 0;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<long>> FindRoleIdsByUserAsync(
        long userId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT r.role_id
            FROM sys_role r
            LEFT JOIN sys_user_role ur ON ur.role_id = r.role_id
            LEFT JOIN sys_user u ON u.user_id = ur.user_id
            WHERE u.user_id = @userId
            """;
        AddParameter(command, "@userId", userId);
        var result = new List<long>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            result.Add(Convert.ToInt64(reader["role_id"], CultureInfo.InvariantCulture));
        return result;
    }

    private async Task<SysRole?> FindUniqueAsync(
        string column, string parameterName, string value, CancellationToken cancellationToken)
    {
        // NOTE: column/parameter are selected only by the two internal callers above, never from request input.
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_role r WHERE r.{column}={parameterName} LIMIT 1";
        AddParameter(command, parameterName, value);
        var rows = await ReadRolesAsync(command, cancellationToken).ConfigureAwait(false);
        return rows.FirstOrDefault();
    }

    private async Task<int> CountAsync(string sql, long roleId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@roleId", roleId);
        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt32(value ?? 0, CultureInfo.InvariantCulture);
    }

    private static async Task<long> ReadLastInsertIdAsync(
        DbConnection connection, DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT LAST_INSERT_ID()";
        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(value ?? 0L, CultureInfo.InvariantCulture);
    }

    private static async Task ReplaceJoinRowsAsync(
        DbConnection connection, DbTransaction transaction, string table, string valueColumn, string valueName,
        long roleId, IReadOnlyList<long> values, CancellationToken cancellationToken)
    {
        await InsertJoinRowsAsync(connection, transaction, table, valueColumn, roleId, values, cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task DeleteJoinRowsAsync(
        DbConnection connection, DbTransaction transaction, string table, long roleId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"DELETE FROM {table} WHERE role_id=@roleId";
        AddParameter(command, "@roleId", roleId);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task InsertJoinRowsAsync(
        DbConnection connection, DbTransaction transaction, string table, string valueColumn,
        long roleId, IReadOnlyList<long> values, CancellationToken cancellationToken)
    {
        var safeValues = values.Where(value => value > 0).Distinct().ToArray();
        foreach (var value in safeValues)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"INSERT INTO {table}(role_id, {valueColumn}) VALUES (@roleId, @value)";
            AddParameter(command, "@roleId", roleId);
            AddParameter(command, "@value", value);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<IReadOnlyList<SysRole>> ReadRolesAsync(
        DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<SysRole>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            rows.Add(Map(reader));
        return rows;
    }

    private static SysRole Map(DbDataReader reader) => new()
    {
        RoleId = ReadLong(reader, "role_id"),
        RoleName = ReadString(reader, "role_name") ?? "",
        RoleKey = ReadString(reader, "role_key") ?? "",
        RoleSort = ReadString(reader, "role_sort") ?? "0",
        DataScope = ReadString(reader, "data_scope") ?? "1",
        MenuCheckStrictly = ReadInt(reader, "menu_check_strictly") == 1,
        DeptCheckStrictly = ReadInt(reader, "dept_check_strictly") == 1,
        Status = ReadString(reader, "status") ?? "0",
        DelFlag = ReadString(reader, "del_flag") ?? "0",
        CreateBy = ReadString(reader, "create_by"),
        CreateTime = ReadDateTime(reader, "create_time"),
        UpdateBy = ReadString(reader, "update_by"),
        UpdateTime = ReadDateTime(reader, "update_time"),
        Remark = ReadString(reader, "remark")
    };

    private static string? ReadString(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToString(reader[column], CultureInfo.InvariantCulture);
    private static long? ReadLong(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToInt64(reader[column], CultureInfo.InvariantCulture);
    private static int? ReadInt(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToInt32(reader[column], CultureInfo.InvariantCulture);
    private static DateTime? ReadDateTime(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToDateTime(reader[column], CultureInfo.InvariantCulture);

    private static void AddInsert(
        DbCommand command, ICollection<string> columns, ICollection<string> values,
        string column, string parameter, object? value)
    {
        columns.Add(column);
        values.Add(parameter);
        AddParameter(command, parameter, value);
    }

    private static object DbValue(object? value) => value ?? DBNull.Value;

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
