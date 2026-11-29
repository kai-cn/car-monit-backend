/*
 * @description 使用参数化 ADO.NET SQL 迁移 Java SysUpgradeInfoMapper 的列表、最新版本和租户软删除。
 * @author GPT-6
 * @date 2026-11-29 23:35:00
 * @dependencies System.Data.Common、MySqlConnector
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>后台 MySQL sys_upgrade_info 仓储。</summary>
public sealed class SysUpgradeInfoRepository(IDbConnectionFactory connectionFactory) : ISysUpgradeInfoRepository
{
    private const string Columns = """
        t.id, t.ver, t.info, t.back_col1, t.eps_id, t.del_flag,
        t.create_by, t.create_time, t.update_by, t.update_time, t.tenant_id
        """;

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<SysUpgradeInfo> Rows, long Total)> QueryAsync(
        SysUpgradeInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = SysUpgradeInfoSqlBuilder.BuildWhere(query);
        var safePage = Math.Max(1, pageNum);
        var safeSize = Math.Clamp(pageSize, 1, 10_000);
        var offset = checked((long)(safePage - 1) * safeSize);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        long total;
        await using (var count = connection.CreateCommand())
        {
            count.CommandText = "SELECT COUNT(1) FROM sys_upgrade_info t" + parts.WhereClause;
            AddParameters(count, parts.Parameters);
            total = Convert.ToInt64(await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
                CultureInfo.InvariantCulture);
        }
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_upgrade_info t{parts.WhereClause} ORDER BY t.create_time DESC, t.id LIMIT @offset, @pageSize";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@offset", offset);
        AddParameter(command, "@pageSize", safeSize);
        return (await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false), total);
    }

    /// <inheritdoc/>
    public async Task<SysUpgradeInfo?> FindNewestAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        // Java mapper 的 newest 查询没有 tenant 条件，保持其“全局最新标记版本”语义。
        command.CommandText = $"SELECT {Columns} FROM sys_upgrade_info t WHERE t.del_flag='0' AND t.back_col1=1 ORDER BY t.update_time DESC LIMIT 1";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<SysUpgradeInfo?> FindByIdAsync(string id, long tenantId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_upgrade_info t WHERE t.id=@id AND t.tenant_id=@tenantId";
        AddParameter(command, "@id", id);
        AddParameter(command, "@tenantId", tenantId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<string> InsertAsync(SysUpgradeInfo item, long userId, long? epsId, long tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        var id = Guid.NewGuid().ToString("N");
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO sys_upgrade_info
                (id, ver, info, back_col1, eps_id, del_flag, create_by, create_time, update_by, update_time, tenant_id)
            VALUES
                (@id, @ver, @info, @backCol1, @epsId, '0', @actor, sysdate(), @actor, sysdate(), @tenantId)
            """;
        AddParameter(command, "@id", id);
        AddParameter(command, "@ver", item.Ver);
        AddParameter(command, "@info", item.Info);
        AddParameter(command, "@backCol1", item.BackCol1);
        AddParameter(command, "@epsId", epsId);
        AddParameter(command, "@actor", userId);
        AddParameter(command, "@tenantId", tenantId);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysUpgradeInfo item, long userId, long tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (string.IsNullOrWhiteSpace(item.Id))
            throw new ArgumentException("修改升级记录必须提供 UUID id。", nameof(item.Id));
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE sys_upgrade_info
            SET ver=@ver, info=@info, back_col1=@backCol1, update_by=@actor, update_time=sysdate()
            WHERE id=@id AND tenant_id=@tenantId AND del_flag='0'
            """;
        AddParameter(command, "@ver", item.Ver);
        AddParameter(command, "@info", item.Info);
        AddParameter(command, "@backCol1", item.BackCol1);
        AddParameter(command, "@actor", userId);
        AddParameter(command, "@id", item.Id);
        AddParameter(command, "@tenantId", tenantId);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<string> ids, long tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var uniqueIds = ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        if (uniqueIds.Length == 0) return 0;
        var parameters = uniqueIds.Select((_, index) => $"@id{index}").ToArray();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"UPDATE sys_upgrade_info SET del_flag='1' WHERE tenant_id=@tenantId AND id IN ({string.Join(", ", parameters)})";
        AddParameter(command, "@tenantId", tenantId);
        for (var index = 0; index < uniqueIds.Length; index++)
            AddParameter(command, parameters[index], uniqueIds[index]);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<SysUpgradeInfo>> ReadRowsAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<SysUpgradeInfo>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) rows.Add(Map(reader));
        return rows;
    }

    private static SysUpgradeInfo Map(DbDataReader reader) => new()
    {
        Id = ReadString(reader, "id"), Ver = ReadString(reader, "ver"), Info = ReadString(reader, "info"),
        BackCol1 = ReadString(reader, "back_col1"), EpsId = ReadLong(reader, "eps_id"),
        DelFlag = ReadString(reader, "del_flag"), CreateBy = ReadLong(reader, "create_by"),
        CreateTime = ReadDateTime(reader, "create_time"), UpdateBy = ReadLong(reader, "update_by"),
        UpdateTime = ReadDateTime(reader, "update_time"), TenantId = ReadLong(reader, "tenant_id")
    };

    private static string? ReadString(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToString(reader[column], CultureInfo.InvariantCulture);
    private static long? ReadLong(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToInt64(reader[column], CultureInfo.InvariantCulture);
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
