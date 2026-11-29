/*
 * @description 基于参数化 ADO.NET SQL 实现 Java SysDictTypeMapper 查询和事务操作。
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

/// <summary>后台 MySQL sys_dict_type 仓储；改名和子数据迁移使用单个 MySQL 事务。</summary>
/// <param name="connectionFactory">后台 MySQL 连接工厂。</param>
public sealed class SysDictTypeRepository(IDbConnectionFactory connectionFactory) : ISysDictTypeRepository
{
    private const string Columns = """
        dict_id, dict_name, dict_type, status, create_by, create_time, update_by, update_time, remark
        """;

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<SysDictType> Rows, long Total)> QueryAsync(
        SysDictTypeQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var clauses = new List<string>();
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(query.DictName))
        {
            clauses.Add("dict_name LIKE CONCAT('%', @dictName, '%')");
            values["@dictName"] = query.DictName.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            clauses.Add("status = @status");
            values["@status"] = query.Status.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.DictType))
        {
            clauses.Add("dict_type LIKE CONCAT('%', @dictType, '%')");
            values["@dictType"] = query.DictType.Trim();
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

        var where = clauses.Count == 0 ? "" : "WHERE " + string.Join(" AND ", clauses);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = $"SELECT COUNT(1) FROM sys_dict_type {where}";
        AddParameters(countCommand, values);
        var totalValue = await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        var total = Convert.ToInt64(totalValue ?? 0L, CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_dict_type {where} ORDER BY create_time DESC LIMIT @pageSize OFFSET @offset";
        AddParameters(command, values);
        var safePage = Math.Max(1, pageNum);
        var safeSize = Math.Clamp(pageSize, 1, 200);
        AddParameter(command, "@pageSize", safeSize);
        AddParameter(command, "@offset", checked((long)(safePage - 1) * safeSize));
        var rows = await ReadAsync(command, cancellationToken).ConfigureAwait(false);
        return (rows, total);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysDictType>> FindAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_dict_type ORDER BY create_time DESC";
        return await ReadAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<SysDictType?> FindByIdAsync(long dictId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_dict_type WHERE dict_id = @dictId LIMIT 1";
        AddParameter(command, "@dictId", dictId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<SysDictType?> FindByTypeAsync(string dictType, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_dict_type WHERE dict_type = @dictType LIMIT 1";
        AddParameter(command, "@dictType", dictType);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<bool> ExistsTypeAsync(
        string dictType, long? exceptDictId = null, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = exceptDictId.HasValue
            ? "SELECT 1 FROM sys_dict_type WHERE dict_type = @dictType AND dict_id <> @dictId LIMIT 1"
            : "SELECT 1 FROM sys_dict_type WHERE dict_type = @dictType LIMIT 1";
        AddParameter(command, "@dictType", dictType);
        if (exceptDictId.HasValue) AddParameter(command, "@dictId", exceptDictId.Value);
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is not null;
    }

    /// <inheritdoc/>
    public async Task<long> InsertAsync(SysDictType item, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO sys_dict_type (dict_name, dict_type, status, remark, create_by, create_time)
            VALUES (@dictName, @dictType, @status, @remark, @createBy, NOW())
            """;
        AddEntityParameters(command, item);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        command.CommandText = "SELECT LAST_INSERT_ID()";
        command.Parameters.Clear();
        var id = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(id ?? 0L, CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAndRenameDataAsync(
        SysDictType item, string oldType, CancellationToken cancellationToken = default)
    {
        if (!item.DictId.HasValue) throw new ArgumentException("修改字典类型必须提供 dictId。", nameof(item));
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE sys_dict_type
                SET dict_name = @dictName, dict_type = @dictType, status = @status,
                    remark = @remark, update_by = @updateBy, update_time = NOW()
                WHERE dict_id = @dictId
                """;
            AddEntityParameters(update, item, includeCreateBy: false);
            AddParameter(update, "@updateBy", (object?)item.UpdateBy ?? DBNull.Value);
            AddParameter(update, "@dictId", item.DictId.Value);
            var changed = await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            if (changed == 0)
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                return false;
            }

            await using (var rename = connection.CreateCommand())
            {
                rename.Transaction = transaction;
                rename.CommandText = "UPDATE sys_dict_data SET dict_type = @newType WHERE dict_type = @oldType";
                AddParameter(rename, "@newType", item.DictType);
                AddParameter(rename, "@oldType", oldType);
                await rename.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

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
    public async Task<int> DeleteIfUnusedAsync(
        IReadOnlyList<long> dictIds, CancellationToken cancellationToken = default)
    {
        if (dictIds.Count == 0) return 0;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var types = new List<(long Id, string Name, string Type)>();
            foreach (var id in dictIds.Distinct())
            {
                await using var select = connection.CreateCommand();
                select.Transaction = transaction;
                select.CommandText = "SELECT dict_id, dict_name, dict_type FROM sys_dict_type WHERE dict_id = @id FOR UPDATE";
                AddParameter(select, "@id", id);
                await using var reader = await select.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    types.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
            }

            foreach (var type in types)
            {
                await using var count = connection.CreateCommand();
                count.Transaction = transaction;
                count.CommandText = "SELECT COUNT(1) FROM sys_dict_data WHERE dict_type = @dictType";
                AddParameter(count, "@dictType", type.Type);
                var value = await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if (Convert.ToInt64(value ?? 0L, CultureInfo.InvariantCulture) > 0L)
                    throw new SysDictTypeInUseException($"{type.Name}已分配,不能删除");
            }

            await using var delete = connection.CreateCommand();
            delete.Transaction = transaction;
            var names = new List<string>();
            var index = 0;
            foreach (var id in types.Select(type => type.Id))
            {
                var name = $"@id{index++}";
                names.Add(name);
                AddParameter(delete, name, id);
            }
            if (names.Count == 0)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return 0;
            }
            delete.CommandText = $"DELETE FROM sys_dict_type WHERE dict_id IN ({string.Join(",", names)})";
            var rows = await delete.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return rows;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private static async Task<IReadOnlyList<SysDictType>> ReadAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<SysDictType>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) rows.Add(Map(reader));
        return rows;
    }

    private static SysDictType Map(DbDataReader reader) => new()
    {
        DictId = reader["dict_id"] is DBNull ? null : Convert.ToInt64(reader["dict_id"], CultureInfo.InvariantCulture),
        DictName = reader["dict_name"] is DBNull ? "" : Convert.ToString(reader["dict_name"], CultureInfo.InvariantCulture) ?? "",
        DictType = reader["dict_type"] is DBNull ? "" : Convert.ToString(reader["dict_type"], CultureInfo.InvariantCulture) ?? "",
        Status = reader["status"] is DBNull ? "0" : Convert.ToString(reader["status"], CultureInfo.InvariantCulture) ?? "0",
        CreateBy = reader["create_by"] is DBNull ? null : Convert.ToString(reader["create_by"], CultureInfo.InvariantCulture),
        CreateTime = reader["create_time"] is DBNull ? null : Convert.ToDateTime(reader["create_time"], CultureInfo.InvariantCulture),
        UpdateBy = reader["update_by"] is DBNull ? null : Convert.ToString(reader["update_by"], CultureInfo.InvariantCulture),
        UpdateTime = reader["update_time"] is DBNull ? null : Convert.ToDateTime(reader["update_time"], CultureInfo.InvariantCulture),
        Remark = reader["remark"] is DBNull ? null : Convert.ToString(reader["remark"], CultureInfo.InvariantCulture)
    };

    private static void AddEntityParameters(DbCommand command, SysDictType item, bool includeCreateBy = true)
    {
        AddParameter(command, "@dictName", item.DictName);
        AddParameter(command, "@dictType", item.DictType);
        AddParameter(command, "@status", item.Status);
        AddParameter(command, "@remark", (object?)item.Remark ?? DBNull.Value);
        if (includeCreateBy) AddParameter(command, "@createBy", (object?)item.CreateBy ?? DBNull.Value);
    }

    private static void AddParameters(DbCommand command, IReadOnlyDictionary<string, object> values)
    {
        foreach (var (name, value) in values) AddParameter(command, name, value);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

}

/// <summary>表示字典类型仍被字典数据引用，不能删除。</summary>
/// <param name="message">被引用的字典类型名称。</param>
public sealed class SysDictTypeInUseException(string message) : Exception(message);
