/*
 * @description 使用参数化 ADO.NET SQL 迁移 Java SysIndexMenuMapper，并将收藏读写限定到当前用户。
 * @author GPT-6
 * @date 2026-11-29 23:25:00
 * @dependencies System.Data.Common、MySqlConnector
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>后台 MySQL 用户常用菜单仓储。</summary>
/// <param name="connectionFactory">后台业务库连接工厂。</param>
public sealed class SysIndexMenuRepository(IDbConnectionFactory connectionFactory) : ISysIndexMenuRepository
{
    private const string FavoriteColumns = """
        id, user_id, menu_id, sort, eps_id, del_flag, create_by, create_time,
        update_by, update_time, tenant_id
        """;

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<SysIndexMenu> Rows, long Total)> QueryCandidatesAsync(
        SysIndexMenuQuery query, long userId, int pageNum, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var parts = SysIndexMenuSqlBuilder.BuildCandidates(query, userId);
        var safePage = Math.Max(1, pageNum);
        var safeSize = Math.Clamp(pageSize, 1, 10_000);
        var offset = checked((long)(safePage - 1) * safeSize);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        long total;
        await using (var count = connection.CreateCommand())
        {
            count.CommandText = "SELECT COUNT(1) " + parts.FromWhere;
            AddParameters(count, parts.Parameters);
            total = Convert.ToInt64(
                await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
                CultureInfo.InvariantCulture);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t2.menu_name AS menu_name2, t1.menu_id, t1.menu_name
            """ + parts.FromWhere + """
             ORDER BY t2.parent_id, t2.order_num, t1.order_num, t1.menu_id
             LIMIT @offset, @pageSize
            """;
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@offset", offset);
        AddParameter(command, "@pageSize", safeSize);

        var rows = new List<SysIndexMenu>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(new SysIndexMenu
            {
                MenuId = Convert.ToInt64(reader["menu_id"], CultureInfo.InvariantCulture),
                MenuName = ReadString(reader, "menu_name"),
                MenuName2 = ReadString(reader, "menu_name2")
            });
        }
        return (rows, total);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysIndexMenu>> FindPinnedAsync(
        long userId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.id, t1.menu_name, CONCAT(t2.path, '/', t1.path) AS menu_url
            FROM sys_index_menu t
            LEFT JOIN sys_menu t1 ON t.menu_id=t1.menu_id
            LEFT JOIN sys_menu t2 ON t1.parent_id=t2.menu_id
            WHERE t.del_flag='0' AND t.user_id=@userId
            ORDER BY t.create_time DESC
            LIMIT 9
            """;
        AddParameter(command, "@userId", userId);
        var rows = new List<SysIndexMenu>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(new SysIndexMenu
            {
                Id = ReadString(reader, "id"),
                MenuName = ReadString(reader, "menu_name"),
                MenuUrl = ReadString(reader, "menu_url")
            });
        }
        return rows;
    }

    /// <inheritdoc/>
    public async Task<SysIndexMenu?> FindByIdAsync(
        string id, long userId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {FavoriteColumns} FROM sys_index_menu WHERE id=@id AND user_id=@userId";
        AddParameter(command, "@id", id);
        AddParameter(command, "@userId", userId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? MapFavorite(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<int> ReplacePinnedAsync(
        IReadOnlyList<long> menuIds, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(menuIds);
        EnsureUser(userId);
        var ids = menuIds.Where(id => id > 0).Distinct().ToArray();
        if (ids.Length == 0) return 0;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var menuId in ids)
                await EnsureMenuAllowedAsync(connection, transaction, menuId, userId, cancellationToken).ConfigureAwait(false);

            foreach (var menuId in ids)
            {
                await using (var delete = connection.CreateCommand())
                {
                    delete.Transaction = transaction;
                    delete.CommandText = "DELETE FROM sys_index_menu WHERE user_id=@userId AND menu_id=@menuId";
                    AddParameter(delete, "@userId", userId);
                    AddParameter(delete, "@menuId", menuId);
                    await delete.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }

                await InsertFavoriteAsync(
                    connection, transaction, menuId, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return ids.Length;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> SaveAsync(
        SysIndexMenu menu, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(menu);
        EnsureUser(userId);
        if (string.IsNullOrWhiteSpace(menu.Id))
        {
            if (menu.MenuId is not > 0) throw new ArgumentException("新增常用菜单必须提供 menuId。", nameof(menu));
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await EnsureMenuAllowedAsync(connection, transaction, menu.MenuId.Value, userId, cancellationToken)
                    .ConfigureAwait(false);
                await InsertFavoriteAsync(
                    connection, transaction, menu.MenuId.Value, userId, epsId, tenantId, cancellationToken,
                    menu.Sort).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                throw;
            }
        }

        await using (var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false))
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                await using (var lockCommand = connection.CreateCommand())
                {
                    lockCommand.Transaction = transaction;
                    lockCommand.CommandText =
                        "SELECT id FROM sys_index_menu WHERE id=@id AND user_id=@userId AND del_flag='0' FOR UPDATE";
                    AddParameter(lockCommand, "@id", menu.Id);
                    AddParameter(lockCommand, "@userId", userId);
                    var found = await lockCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                    if (found is null || found is DBNull)
                    {
                        await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                        return false;
                    }
                }

                if (menu.MenuId is > 0)
                    await EnsureMenuAllowedAsync(connection, transaction, menu.MenuId.Value, userId, cancellationToken)
                        .ConfigureAwait(false);

                var sets = new List<string>();
                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                if (menu.MenuId.HasValue)
                {
                    sets.Add("menu_id=@menuId");
                    AddParameter(command, "@menuId", menu.MenuId.Value);
                }
                if (menu.Sort.HasValue)
                {
                    sets.Add("sort=@sort");
                    AddParameter(command, "@sort", menu.Sort.Value);
                }
                sets.Add("eps_id=@epsId");
                sets.Add("update_by=@userId");
                sets.Add("update_time=sysdate()");
                AddParameter(command, "@epsId", epsId);
                AddParameter(command, "@userId", userId);
                AddParameter(command, "@id", menu.Id);
                command.CommandText =
                    $"UPDATE sys_index_menu SET {string.Join(", ", sets)} WHERE id=@id AND user_id=@userId";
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
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(
        IReadOnlyList<string> ids, long userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        EnsureUser(userId);
        var uniqueIds = ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        if (uniqueIds.Length == 0) return 0;
        var placeholders = uniqueIds.Select((_, index) => $"@id{index}").ToArray();

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText =
            $"UPDATE sys_index_menu SET del_flag='1' WHERE user_id=@userId AND id IN ({string.Join(", ", placeholders)})";
        AddParameter(command, "@userId", userId);
        for (var index = 0; index < uniqueIds.Length; index++)
            AddParameter(command, placeholders[index], uniqueIds[index]);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task EnsureMenuAllowedAsync(
        DbConnection connection, DbTransaction transaction, long menuId, long userId,
        CancellationToken cancellationToken)
    {
        var authorization = userId == 1
            ? ""
            : """
              AND EXISTS (
                  SELECT 1 FROM sys_role_menu rm
                  INNER JOIN sys_user_role ur ON ur.role_id=rm.role_id
                  WHERE rm.menu_id=m.menu_id AND ur.user_id=@userId
              )
              """;
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT m.menu_id
            FROM sys_menu m
            WHERE m.menu_id=@menuId
              AND m.menu_type='C'
              AND m.visible='0'
              AND NOT EXISTS (
                  SELECT 1 FROM sys_menu child
                  WHERE child.menu_type='C' AND child.parent_id=m.menu_id
              )
            """ + authorization + " FOR UPDATE";
        AddParameter(command, "@menuId", menuId);
        if (userId != 1) AddParameter(command, "@userId", userId);
        var found = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (found is null || found is DBNull)
            throw new SysIndexMenuForbiddenException("只能收藏当前用户有权访问的可见页面菜单。");
    }

    private static async Task InsertFavoriteAsync(
        DbConnection connection, DbTransaction transaction, long menuId, long userId,
        long? epsId, long? tenantId, CancellationToken cancellationToken, int? sort = null)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO sys_index_menu
                (id, user_id, menu_id, sort, eps_id, del_flag,
                 create_by, create_time, update_by, update_time, tenant_id)
            VALUES
                (@id, @userId, @menuId, @sort, @epsId, '0',
                 @actor, sysdate(), @actor, sysdate(), @tenantId)
            """;
        AddParameter(command, "@id", Guid.NewGuid().ToString("N"));
        AddParameter(command, "@userId", userId);
        AddParameter(command, "@menuId", menuId);
        AddParameter(command, "@sort", sort);
        AddParameter(command, "@epsId", epsId);
        AddParameter(command, "@actor", userId);
        AddParameter(command, "@tenantId", tenantId);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static SysIndexMenu MapFavorite(DbDataReader reader) => new()
    {
        Id = ReadString(reader, "id"),
        UserId = ReadNullableLong(reader, "user_id"),
        MenuId = ReadNullableLong(reader, "menu_id"),
        Sort = ReadNullableInt(reader, "sort"),
        EpsId = ReadNullableLong(reader, "eps_id"),
        DelFlag = ReadString(reader, "del_flag"),
        CreateBy = ReadNullableLong(reader, "create_by"),
        CreateTime = ReadDateTime(reader, "create_time"),
        UpdateBy = ReadNullableLong(reader, "update_by"),
        UpdateTime = ReadDateTime(reader, "update_time"),
        TenantId = ReadNullableLong(reader, "tenant_id")
    };

    private static string? ReadString(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToString(reader[column], CultureInfo.InvariantCulture);

    private static long? ReadNullableLong(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToInt64(reader[column], CultureInfo.InvariantCulture);

    private static int? ReadNullableInt(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToInt32(reader[column], CultureInfo.InvariantCulture);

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

    private static void EnsureUser(long userId)
    {
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));
    }
}
