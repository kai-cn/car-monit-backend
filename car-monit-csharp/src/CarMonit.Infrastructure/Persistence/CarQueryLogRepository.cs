using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Audit;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>使用参数化 ADO.NET SQL 访问 MySQL car_query_log。</summary>
/// <param name="connectionFactory">后台管理 MySQL 连接工厂。</param>
public sealed class CarQueryLogRepository(IDbConnectionFactory connectionFactory) : ICarQueryLogRepository
{
    private const string Columns = """
        t.id, t.user_id, t.user_name, t.user_ip, t.model_type, t.menu_point,
        t.query_condition, t.back_col1, t.back_col2, t.remark, t.status, t.sort,
        t.eps_id, t.del_flag, t.create_by, t.create_time, t.update_by, t.update_time, t.tenant_id
        """;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarQueryLog>> QueryAsync(CarQueryLogQuery query, CancellationToken cancellationToken = default)
    {
        var parts = CarQueryLogSqlBuilder.Build(query);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + " " + parts.FromSql + " " + parts.WhereSql +
            " ORDER BY t.create_time DESC, t.id";
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarQueryLog> Rows, long Total)> QueryPageAsync(
        CarQueryLogQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = CarQueryLogSqlBuilder.Build(query);
        var size = Math.Clamp(pageSize, 1, 200);
        var offset = checked((long)(Math.Max(1, pageNum) - 1) * size);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(1) " + parts.FromSql + " " + parts.WhereSql;
        AddParameters(countCommand, parts.Parameters);
        var total = Convert.ToInt64(await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
            CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + " " + parts.FromSql + " " + parts.WhereSql +
            " ORDER BY t.create_time DESC, t.id LIMIT @pageSize OFFSET @offset";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@pageSize", size);
        AddParameter(command, "@offset", offset);
        return (await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false), total);
    }

    /// <inheritdoc/>
    public async Task<CarQueryLog?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + " FROM car_query_log t WHERE t.id = @id LIMIT 1";
        AddParameter(command, "@id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarQueryLog item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        ValidateText(item);
        var isUpdate = !string.IsNullOrWhiteSpace(item.Id);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        try
        {
            var now = ChinaLocalNow();
            if (isUpdate)
            {
                var values = ToDatabaseValues(item);
                values["update_by"] = userId;
                values["update_time"] = now;
                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = "UPDATE car_query_log SET " +
                    string.Join(", ", values.Keys.Select(key => key + " = @" + key)) +
                    " WHERE id = @id AND del_flag = '0'";
                AddParameters(command, values);
                AddParameter(command, "@id", item.Id!);
                if (await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 0)
                    throw new KeyNotFoundException("查询日志不存在或已删除。");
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
                item.Status ??= "0";
                var values = ToDatabaseValues(item);
                var columns = values.Keys.ToArray();
                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = "INSERT INTO car_query_log (" + string.Join(", ", columns) +
                    ") VALUES (" + string.Join(", ", columns.Select(column => "@" + column)) + ")";
                AddParameters(command, values);
                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return item.Id!;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多处理 500 条查询日志。");
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var placeholders = new List<string>();
        for (var index = 0; index < normalized.Length; index++)
        {
            var name = "@id" + index;
            placeholders.Add(name);
            AddParameter(command, name, normalized[index]);
        }
        command.CommandText = "UPDATE car_query_log SET del_flag = '1', update_time = @updateTime " +
            "WHERE del_flag = '0' AND id IN (" + string.Join(", ", placeholders) + ")";
        AddParameter(command, "@updateTime", ChinaLocalNow());
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void ValidateText(CarQueryLog item)
    {
        CheckLength(item.UserId, 100, nameof(item.UserId));
        CheckLength(item.UserName, 100, nameof(item.UserName));
        CheckLength(item.UserIp, 100, nameof(item.UserIp));
        CheckLength(item.ModelType, 10, nameof(item.ModelType));
        CheckLength(item.MenuPoint, 10, nameof(item.MenuPoint));
        CheckLength(item.BackCol1, 100, nameof(item.BackCol1));
        CheckLength(item.BackCol2, 100, nameof(item.BackCol2));
        CheckLength(item.Remark, 500, nameof(item.Remark));
        if (item.QueryCondition is not null && Encoding.UTF8.GetByteCount(item.QueryCondition) > 65_535)
            throw new ArgumentOutOfRangeException(nameof(item.QueryCondition), "查询条件文本超过 MySQL TEXT 容量。");
    }

    private static void CheckLength(string? value, int maxLength, string parameterName)
    {
        if (value?.Length > maxLength)
            throw new ArgumentOutOfRangeException(parameterName, "输入值超过数据库列长度。");
    }

    private static Dictionary<string, object?> ToDatabaseValues(CarQueryLog item)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["user_id"] = item.UserId, ["user_name"] = item.UserName, ["user_ip"] = item.UserIp,
            ["model_type"] = item.ModelType, ["menu_point"] = item.MenuPoint, ["query_condition"] = item.QueryCondition,
            ["back_col1"] = item.BackCol1, ["back_col2"] = item.BackCol2, ["remark"] = item.Remark,
            ["status"] = item.Status, ["sort"] = item.Sort, ["eps_id"] = item.EpsId,
            ["del_flag"] = item.DelFlag, ["create_by"] = item.CreateBy, ["create_time"] = item.CreateTime,
            ["update_by"] = item.UpdateBy, ["update_time"] = item.UpdateTime, ["tenant_id"] = item.TenantId
        };
        foreach (var key in values.Where(pair => pair.Value is null).Select(pair => pair.Key).ToArray())
            values.Remove(key);
        return values;
    }

    private static async Task<IReadOnlyList<CarQueryLog>> ReadRowsAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<CarQueryLog>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) rows.Add(Map(reader));
        return rows;
    }

    private static CarQueryLog Map(DbDataReader reader) => new()
    {
        Id = ReadString(reader, "id"), UserId = ReadString(reader, "user_id"),
        UserName = ReadString(reader, "user_name"), UserIp = ReadString(reader, "user_ip"),
        ModelType = ReadString(reader, "model_type"), MenuPoint = ReadString(reader, "menu_point"),
        QueryCondition = ReadString(reader, "query_condition"), BackCol1 = ReadString(reader, "back_col1"),
        BackCol2 = ReadString(reader, "back_col2"), Remark = ReadString(reader, "remark"),
        Status = ReadString(reader, "status"), Sort = ReadInt(reader, "sort"),
        EpsId = ReadLong(reader, "eps_id"), DelFlag = ReadString(reader, "del_flag"),
        CreateBy = ReadLong(reader, "create_by"), CreateTime = ReadDateTime(reader, "create_time"),
        UpdateBy = ReadLong(reader, "update_by"), UpdateTime = ReadDateTime(reader, "update_time"),
        TenantId = ReadLong(reader, "tenant_id")
    };

    private static string? ReadString(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToString(reader[name], CultureInfo.InvariantCulture);
    private static int? ReadInt(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt32(reader[name], CultureInfo.InvariantCulture);
    private static long? ReadLong(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt64(reader[name], CultureInfo.InvariantCulture);
    private static DateTime? ReadDateTime(DbDataReader reader, string name) =>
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
        foreach (var pair in values) AddParameter(command, pair.Key, pair.Value ?? DBNull.Value);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
