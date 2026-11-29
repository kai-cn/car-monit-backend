/*
 * @description 基于参数化 ADO.NET SQL 实现 Java SysConfigMapper 的查询与 CRUD。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies System.Data.Common
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>后台 MySQL sys_config 仓储；所有用户值均通过 DbParameter 传递。</summary>
/// <param name="connectionFactory">后台 MySQL 连接工厂。</param>
public sealed class SysConfigRepository(IDbConnectionFactory connectionFactory) : ISysConfigRepository
{
    private const string SelectColumns = """
        config_id, config_name, config_key, config_value, config_type,
        create_by, create_time, update_by, update_time, remark
        """;

    /// <inheritdoc/>
    public async Task<SysConfigPage> QueryAsync(
        SysConfigQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (where, parameters) = BuildWhere(query);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = $"SELECT COUNT(1) FROM sys_config {where}";
        AddParameters(countCommand, parameters);
        var countValue = await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        var total = Convert.ToInt64(countValue ?? 0L, CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {SelectColumns}
            FROM sys_config
            {where}
            ORDER BY config_id DESC
            LIMIT @pageSize OFFSET @offset
            """;
        AddParameters(command, parameters);
        AddParameter(command, "@pageSize", pageSize);
        AddParameter(command, "@offset", checked((long)(pageNum - 1) * pageSize));

        var rows = new List<SysConfig>(Math.Min(pageSize, 100));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(Map(reader));
        }
        return new SysConfigPage(rows, total);
    }

    /// <inheritdoc/>
    public async Task<SysConfig?> FindByIdAsync(long configId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {SelectColumns} FROM sys_config WHERE config_id = @configId LIMIT 1";
        AddParameter(command, "@configId", configId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<SysConfig?> FindByKeyAsync(string configKey, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {SelectColumns} FROM sys_config WHERE config_key = @configKey LIMIT 1";
        AddParameter(command, "@configKey", configKey);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<bool> ExistsKeyAsync(
        string configKey, long? exceptConfigId = null, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = exceptConfigId.HasValue
            ? "SELECT 1 FROM sys_config WHERE config_key = @configKey AND config_id <> @exceptId LIMIT 1"
            : "SELECT 1 FROM sys_config WHERE config_key = @configKey LIMIT 1";
        AddParameter(command, "@configKey", configKey);
        if (exceptConfigId.HasValue) AddParameter(command, "@exceptId", exceptConfigId.Value);
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is not null;
    }

    /// <inheritdoc/>
    public async Task<long> InsertAsync(SysConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO sys_config
                (config_name, config_key, config_value, config_type, create_by, remark, create_time)
            VALUES
                (@configName, @configKey, @configValue, @configType, @createBy, @remark, NOW())
            """;
        AddConfigParameters(command, config);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        command.CommandText = "SELECT LAST_INSERT_ID()";
        command.Parameters.Clear();
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false),
            CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!config.ConfigId.HasValue) throw new ArgumentException("修改配置必须提供 configId。", nameof(config));
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE sys_config
            SET config_name = @configName, config_key = @configKey,
                config_value = @configValue, config_type = @configType,
                update_by = @updateBy, remark = @remark, update_time = NOW()
            WHERE config_id = @configId
            """;
        AddParameter(command, "@configName", config.ConfigName);
        AddParameter(command, "@configKey", config.ConfigKey);
        AddParameter(command, "@configValue", config.ConfigValue);
        AddParameter(command, "@configType", config.ConfigType);
        AddParameter(command, "@updateBy", (object?)config.UpdateBy ?? DBNull.Value);
        AddParameter(command, "@remark", (object?)config.Remark ?? DBNull.Value);
        AddParameter(command, "@configId", config.ConfigId.Value);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(
        IReadOnlyList<long> configIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configIds);
        if (configIds.Count == 0) return 0;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var placeholders = new List<string>(configIds.Count);
        for (var index = 0; index < configIds.Count; index++)
        {
            var name = $"@id{index}";
            placeholders.Add(name);
            AddParameter(command, name, configIds[index]);
        }
        command.CommandText = $"DELETE FROM sys_config WHERE config_id IN ({string.Join(",", placeholders)})";
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> GetAllKeysAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT config_key FROM sys_config";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var keys = new List<string>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!reader.IsDBNull(0)) keys.Add(reader.GetString(0));
        }
        return keys;
    }

    private static (string Where, Dictionary<string, object> Parameters) BuildWhere(SysConfigQuery query)
    {
        var clauses = new List<string>();
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(query.ConfigName))
        {
            clauses.Add("config_name LIKE CONCAT('%', @configName, '%')");
            values["@configName"] = query.ConfigName.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.ConfigType))
        {
            clauses.Add("config_type = @configType");
            values["@configType"] = query.ConfigType.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.ConfigKey))
        {
            clauses.Add("config_key LIKE CONCAT('%', @configKey, '%')");
            values["@configKey"] = query.ConfigKey.Trim();
        }
        if (query.BeginTime.HasValue)
        {
            clauses.Add("DATE(create_time) >= @beginTime");
            values["@beginTime"] = query.BeginTime.Value.Date;
        }
        if (query.EndTime.HasValue)
        {
            clauses.Add("DATE(create_time) <= @endTime");
            values["@endTime"] = query.EndTime.Value.Date;
        }
        return (clauses.Count == 0 ? "" : "WHERE " + string.Join(" AND ", clauses), values);
    }

    private static SysConfig Map(DbDataReader reader) => new()
    {
        ConfigId = ReadNullableInt64(reader, "config_id"),
        ConfigName = ReadString(reader, "config_name"),
        ConfigKey = ReadString(reader, "config_key"),
        ConfigValue = ReadString(reader, "config_value"),
        ConfigType = ReadString(reader, "config_type"),
        CreateBy = ReadNullableString(reader, "create_by"),
        CreateTime = ReadNullableDateTime(reader, "create_time"),
        UpdateBy = ReadNullableString(reader, "update_by"),
        UpdateTime = ReadNullableDateTime(reader, "update_time"),
        Remark = ReadNullableString(reader, "remark")
    };

    private static string ReadString(DbDataReader reader, string name) =>
        ReadNullableString(reader, name) ?? "";

    private static string? ReadNullableString(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToString(reader[name], CultureInfo.InvariantCulture);

    private static long? ReadNullableInt64(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt64(reader[name], CultureInfo.InvariantCulture);

    private static DateTime? ReadNullableDateTime(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToDateTime(reader[name], CultureInfo.InvariantCulture);

    private static void AddConfigParameters(DbCommand command, SysConfig config)
    {
        AddParameter(command, "@configName", config.ConfigName);
        AddParameter(command, "@configKey", config.ConfigKey);
        AddParameter(command, "@configValue", config.ConfigValue);
        AddParameter(command, "@configType", config.ConfigType);
        AddParameter(command, "@createBy", (object?)config.CreateBy ?? DBNull.Value);
        AddParameter(command, "@remark", (object?)config.Remark ?? DBNull.Value);
    }

    private static void AddParameters(DbCommand command, IReadOnlyDictionary<string, object> parameters)
    {
        foreach (var (name, value) in parameters) AddParameter(command, name, value);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
