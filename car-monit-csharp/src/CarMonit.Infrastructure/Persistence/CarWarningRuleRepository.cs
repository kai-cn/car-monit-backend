using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>使用参数化 ADO.NET SQL 实现 car_warning_rule 持久化。</summary>
/// <param name="connectionFactory">后台 MySQL 连接工厂。</param>
public sealed class CarWarningRuleRepository(IDbConnectionFactory connectionFactory) : ICarWarningRuleRepository
{
    private const string Columns = """
        t.id, t.rule_name, t.notice_range_id, t.notice_range_anme, t.notice,
        t.notice_type, t.notice_user_id, t.notice_user_name, t.org_id, t.org_name,
        t.back_col1, t.back_col2, t.remark, t.status, t.sort, t.eps_id,
        t.del_flag, t.create_by, t.create_time, t.update_by, t.update_time, t.tenant_id
        """;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarWarningRule>> QueryAsync(
        CarWarningRuleQuery query, CancellationToken cancellationToken = default)
    {
        var parts = CarWarningRuleSqlBuilder.Build(query);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} {parts.FromSql} {parts.WhereSql} ORDER BY t.create_time DESC, t.id";
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarWarningRule> Rows, long Total)> QueryPageAsync(
        CarWarningRuleQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = CarWarningRuleSqlBuilder.Build(query);
        var safePage = Math.Max(1, pageNum);
        var safeSize = Math.Clamp(pageSize, 1, 200);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = $"SELECT COUNT(1) {parts.FromSql} {parts.WhereSql}";
        AddParameters(countCommand, parts.Parameters);
        var total = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
            CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {Columns} {parts.FromSql} {parts.WhereSql}
            ORDER BY t.create_time DESC, t.id
            LIMIT @pageSize OFFSET @offset
            """;
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@pageSize", safeSize);
        AddParameter(command, "@offset", checked((long)(safePage - 1) * safeSize));
        return (await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false), total);
    }

    /// <inheritdoc/>
    public async Task<CarWarningRule?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM car_warning_rule t WHERE t.id = @id LIMIT 1";
        AddParameter(command, "@id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarWarningRule item, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        try
        {
            var now = ChinaLocalNow();
            if (!string.IsNullOrWhiteSpace(item.Id))
            {
                var values = ToDatabaseValues(item);
                values["update_by"] = userId;
                values["update_time"] = now;
                var assignments = values.Keys.Select(column => $"{column} = @{column}");
                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = $"""
                    UPDATE car_warning_rule SET {string.Join(", ", assignments)}
                    WHERE id = @id
                    """;
                AddParameters(command, values);
                AddParameter(command, "@id", item.Id);
                var affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                if (affected == 0)
                {
                    throw new KeyNotFoundException($"预警规则 {item.Id} 不存在。");
                }
            }
            else
            {
                item.Id = Guid.NewGuid().ToString("N");
                item.DelFlag = "0";
                item.CreateBy = userId;
                item.CreateTime = now;
                item.UpdateBy = userId;
                item.UpdateTime = now;
                item.EpsId = epsId;
                item.TenantId = tenantId;
                var values = ToDatabaseValues(item);
                var columns = values.Keys.ToArray();
                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = $"""
                    INSERT INTO car_warning_rule ({string.Join(", ", columns)})
                    VALUES ({string.Join(", ", columns.Select(column => "@" + column))})
                    """;
                AddParameters(command, values);
                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return item.Id;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<int> SoftDeleteAsync(
        IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多处理 500 条预警规则。");

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var placeholders = new List<string>();
        for (var index = 0; index < normalized.Length; index++)
        {
            var name = $"@id{index}";
            placeholders.Add(name);
            AddParameter(command, name, normalized[index]);
        }

        command.CommandText = $"""
            UPDATE car_warning_rule
            SET del_flag = '1', update_time = @updateTime
            WHERE del_flag = '0' AND id IN ({string.Join(", ", placeholders)})
            """;
        AddParameter(command, "@updateTime", ChinaLocalNow());
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string, object?> ToDatabaseValues(CarWarningRule item)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["rule_name"] = item.RuleName,
            ["notice_range_id"] = item.NoticeRangeId,
            ["notice_range_anme"] = item.NoticeRangeAnme,
            ["notice"] = item.Notice,
            ["notice_type"] = item.NoticeType,
            ["notice_user_id"] = item.NoticeUserId,
            ["notice_user_name"] = item.NoticeUserName,
            ["org_id"] = item.OrgId,
            ["org_name"] = item.OrgName,
            ["back_col1"] = item.BackCol1,
            ["back_col2"] = item.BackCol2,
            ["remark"] = item.Remark,
            ["status"] = item.Status,
            ["sort"] = item.Sort,
            ["eps_id"] = item.EpsId,
            ["del_flag"] = item.DelFlag,
            ["create_by"] = item.CreateBy,
            ["create_time"] = item.CreateTime,
            ["update_by"] = item.UpdateBy,
            ["update_time"] = item.UpdateTime,
            ["tenant_id"] = item.TenantId
        };
        foreach (var key in values.Where(pair => pair.Value is null).Select(pair => pair.Key).ToArray())
        {
            values.Remove(key);
        }
        return values;
    }

    private static async Task<IReadOnlyList<CarWarningRule>> ReadRowsAsync(
        DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<CarWarningRule>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(Map(reader));
        }
        return rows;
    }

    private static CarWarningRule Map(DbDataReader reader) => new()
    {
        Id = ReadString(reader, "id"),
        RuleName = ReadOptionalString(reader, "rule_name"),
        NoticeRangeId = ReadOptionalString(reader, "notice_range_id"),
        NoticeRangeAnme = ReadOptionalString(reader, "notice_range_anme"),
        Notice = ReadOptionalString(reader, "notice"),
        NoticeType = ReadOptionalString(reader, "notice_type"),
        NoticeUserId = ReadOptionalString(reader, "notice_user_id"),
        NoticeUserName = ReadOptionalString(reader, "notice_user_name"),
        OrgId = ReadOptionalString(reader, "org_id"),
        OrgName = ReadOptionalString(reader, "org_name"),
        BackCol1 = ReadOptionalString(reader, "back_col1"),
        BackCol2 = ReadOptionalString(reader, "back_col2"),
        Remark = ReadOptionalString(reader, "remark"),
        Status = ReadOptionalString(reader, "status"),
        Sort = ReadOptionalInt(reader, "sort"),
        EpsId = ReadOptionalLong(reader, "eps_id"),
        DelFlag = ReadOptionalString(reader, "del_flag"),
        CreateBy = ReadOptionalLong(reader, "create_by"),
        CreateTime = ReadOptionalDateTime(reader, "create_time"),
        UpdateBy = ReadOptionalLong(reader, "update_by"),
        UpdateTime = ReadOptionalDateTime(reader, "update_time"),
        TenantId = ReadOptionalLong(reader, "tenant_id")
    };

    private static string? ReadString(DbDataReader reader, string name) => ReadOptionalString(reader, name) ?? "";
    private static string? ReadOptionalString(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToString(reader[name], CultureInfo.InvariantCulture);
    private static int? ReadOptionalInt(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt32(reader[name], CultureInfo.InvariantCulture);
    private static long? ReadOptionalLong(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt64(reader[name], CultureInfo.InvariantCulture);
    private static DateTime? ReadOptionalDateTime(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToDateTime(reader[name], CultureInfo.InvariantCulture);

    private static DateTime ChinaLocalNow()
    {
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"); }
        return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime;
    }

    private static void AddParameters(DbCommand command, IReadOnlyDictionary<string, object?> values)
    {
        foreach (var (name, value) in values) AddParameter(command, name, value ?? DBNull.Value);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
