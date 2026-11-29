/*
 * @description 通过参数化 ADO.NET SQL 实现 Java SysDictDataMapper 数据访问。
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

/// <summary>后台 MySQL sys_dict_data 仓储，字典数据规模小，不访问车辆大表。</summary>
/// <param name="connectionFactory">后台 MySQL 连接工厂。</param>
public sealed class SysDictDataRepository(IDbConnectionFactory connectionFactory) : ISysDictDataRepository
{
    private const string Columns = """
        dict_code, dict_sort, dict_label, dict_value, dict_type, css_class,
        list_class, is_default, status, create_by, create_time, update_by, update_time, remark
        """;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysDictData>> QueryAsync(
        SysDictDataQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var clauses = new List<string>();
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(query.DictType))
        {
            clauses.Add("dict_type = @dictType");
            parameters["@dictType"] = query.DictType.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.DictLabel))
        {
            clauses.Add("dict_label LIKE CONCAT('%', @dictLabel, '%')");
            parameters["@dictLabel"] = query.DictLabel.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            clauses.Add("status = @status");
            parameters["@status"] = query.Status.Trim();
        }

        var where = clauses.Count == 0 ? "" : "WHERE " + string.Join(" AND ", clauses);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_dict_data {where} ORDER BY dict_sort ASC";
        AddParameters(command, parameters);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<SysDictData> Rows, long Total)> QueryPageAsync(
        SysDictDataQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var clauses = new List<string>();
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(query.DictType))
        {
            clauses.Add("dict_type = @dictType");
            parameters["@dictType"] = query.DictType.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.DictLabel))
        {
            clauses.Add("dict_label LIKE CONCAT('%', @dictLabel, '%')");
            parameters["@dictLabel"] = query.DictLabel.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            clauses.Add("status = @status");
            parameters["@status"] = query.Status.Trim();
        }

        var where = clauses.Count == 0 ? "" : "WHERE " + string.Join(" AND ", clauses);
        var safePage = Math.Max(1, pageNum);
        var safeSize = Math.Clamp(pageSize, 1, 200);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = $"SELECT COUNT(1) FROM sys_dict_data {where}";
        AddParameters(countCommand, parameters);
        var totalValue = await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        var total = Convert.ToInt64(totalValue ?? 0L, CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_dict_data {where} ORDER BY dict_sort ASC LIMIT @pageSize OFFSET @offset";
        AddParameters(command, parameters);
        AddParameter(command, "@pageSize", safeSize);
        AddParameter(command, "@offset", checked((long)(safePage - 1) * safeSize));
        var rows = await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
        return (rows, total);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysDictData>> FindActiveByTypeAsync(
        string dictType, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_dict_data WHERE status = '0' AND dict_type = @dictType ORDER BY dict_sort ASC";
        AddParameter(command, "@dictType", dictType);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysDictData>> FindActiveByTypesAsync(
        IReadOnlyList<string> dictTypes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dictTypes);
        if (dictTypes.Count == 0) return [];
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var placeholders = new List<string>(dictTypes.Count);
        for (var index = 0; index < dictTypes.Count; index++)
        {
            var name = $"@dictType{index}";
            placeholders.Add(name);
            AddParameter(command, name, dictTypes[index]);
        }
        command.CommandText = $"""
            SELECT {Columns}
            FROM sys_dict_data
            WHERE status = '0' AND dict_type IN ({string.Join(",", placeholders)})
            ORDER BY dict_type ASC, dict_sort ASC
            """;
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<SysDictData?> FindByIdAsync(long dictCode, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_dict_data WHERE dict_code = @dictCode LIMIT 1";
        AddParameter(command, "@dictCode", dictCode);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<string?> FindLabelAsync(
        string dictType, string dictValue, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT dict_label FROM sys_dict_data WHERE dict_type = @dictType AND dict_value = @dictValue LIMIT 1";
        AddParameter(command, "@dictType", dictType);
        AddParameter(command, "@dictValue", dictValue);
        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return value is null or DBNull ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public async Task<long> CountByTypeAsync(string dictType, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(1) FROM sys_dict_data WHERE dict_type = @dictType";
        AddParameter(command, "@dictType", dictType);
        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(value ?? 0L, CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public async Task<long> InsertAsync(SysDictData item, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO sys_dict_data
                (dict_sort, dict_label, dict_value, dict_type, css_class, list_class,
                 is_default, status, remark, create_by, create_time)
            VALUES
                (@dictSort, @dictLabel, @dictValue, @dictType, @cssClass, @listClass,
                 @isDefault, @status, @remark, @createBy, NOW())
            """;
        AddItemParameters(command, item);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        command.CommandText = "SELECT LAST_INSERT_ID()";
        command.Parameters.Clear();
        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(value ?? 0L, CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysDictData item, CancellationToken cancellationToken = default)
    {
        if (!item.DictCode.HasValue) throw new ArgumentException("修改字典项必须提供 dictCode。", nameof(item));
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE sys_dict_data
            SET dict_sort = @dictSort, dict_label = @dictLabel, dict_value = @dictValue,
                dict_type = @dictType, css_class = @cssClass, list_class = @listClass,
                is_default = @isDefault, status = @status, remark = @remark,
                update_by = @updateBy, update_time = NOW()
            WHERE dict_code = @dictCode
            """;
        AddParameter(command, "@dictSort", item.DictSort);
        AddParameter(command, "@dictLabel", item.DictLabel);
        AddParameter(command, "@dictValue", item.DictValue);
        AddParameter(command, "@dictType", item.DictType);
        AddParameter(command, "@cssClass", (object?)item.CssClass ?? DBNull.Value);
        AddParameter(command, "@listClass", (object?)item.ListClass ?? DBNull.Value);
        AddParameter(command, "@isDefault", item.IsDefault);
        AddParameter(command, "@status", item.Status);
        AddParameter(command, "@remark", (object?)item.Remark ?? DBNull.Value);
        AddParameter(command, "@updateBy", (object?)item.UpdateBy ?? DBNull.Value);
        AddParameter(command, "@dictCode", item.DictCode.Value);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(
        IReadOnlyList<long> dictCodes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dictCodes);
        if (dictCodes.Count == 0) return 0;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var names = new List<string>(dictCodes.Count);
        for (var index = 0; index < dictCodes.Count; index++)
        {
            var name = $"@dictCode{index}";
            names.Add(name);
            AddParameter(command, name, dictCodes[index]);
        }
        command.CommandText = $"DELETE FROM sys_dict_data WHERE dict_code IN ({string.Join(",", names)})";
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> GetAllTypesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT DISTINCT dict_type FROM sys_dict_data";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var types = new List<string>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!reader.IsDBNull(0)) types.Add(reader.GetString(0));
        }
        return types;
    }

    private static async Task<IReadOnlyList<SysDictData>> ReadRowsAsync(
        DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<SysDictData>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) rows.Add(Map(reader));
        return rows;
    }

    private static SysDictData Map(DbDataReader reader) => new()
    {
        DictCode = ReadInt64(reader, "dict_code"),
        DictSort = ReadInt64(reader, "dict_sort") ?? 0,
        DictLabel = ReadString(reader, "dict_label"),
        DictValue = ReadString(reader, "dict_value"),
        DictType = ReadString(reader, "dict_type"),
        CssClass = ReadNullableString(reader, "css_class"),
        ListClass = ReadNullableString(reader, "list_class"),
        IsDefault = ReadString(reader, "is_default"),
        Status = ReadString(reader, "status"),
        CreateBy = ReadNullableString(reader, "create_by"),
        CreateTime = ReadDateTime(reader, "create_time"),
        UpdateBy = ReadNullableString(reader, "update_by"),
        UpdateTime = ReadDateTime(reader, "update_time"),
        Remark = ReadNullableString(reader, "remark")
    };

    private static string ReadString(DbDataReader reader, string column) =>
        ReadNullableString(reader, column) ?? "";

    private static string? ReadNullableString(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToString(reader[column], CultureInfo.InvariantCulture);

    private static long? ReadInt64(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToInt64(reader[column], CultureInfo.InvariantCulture);

    private static DateTime? ReadDateTime(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToDateTime(reader[column], CultureInfo.InvariantCulture);

    private static void AddItemParameters(DbCommand command, SysDictData item)
    {
        AddParameter(command, "@dictSort", item.DictSort);
        AddParameter(command, "@dictLabel", item.DictLabel);
        AddParameter(command, "@dictValue", item.DictValue);
        AddParameter(command, "@dictType", item.DictType);
        AddParameter(command, "@cssClass", (object?)item.CssClass ?? DBNull.Value);
        AddParameter(command, "@listClass", (object?)item.ListClass ?? DBNull.Value);
        AddParameter(command, "@isDefault", item.IsDefault);
        AddParameter(command, "@status", item.Status);
        AddParameter(command, "@remark", (object?)item.Remark ?? DBNull.Value);
        AddParameter(command, "@createBy", (object?)item.CreateBy ?? DBNull.Value);
    }

    private static void AddParameters(DbCommand command, IReadOnlyDictionary<string, object> parameters)
    {
        foreach (var (key, value) in parameters) AddParameter(command, key, value);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
