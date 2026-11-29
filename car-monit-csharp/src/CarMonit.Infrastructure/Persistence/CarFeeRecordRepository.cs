using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>使用参数化 ADO.NET SQL 实现管理库 car_fee_record 读写。</summary>
/// <param name="connectionFactory">管理 MySQL 连接工厂。</param>
/// <remarks>此表保存异常单关联的管理型收费记录，不承接 ODS/交易分区中的原始收费事实数据。</remarks>
public sealed class CarFeeRecordRepository(IDbConnectionFactory connectionFactory) : ICarFeeRecordRepository
{
    private const string Columns = """
        t.id, t.car_id, t.car_no, t.car_type, t.car_vehicle,
        t.in_station_id, t.in_station, t.in_time, t.out_station_id,
        t.out_station, t.out_time, t.charge_type, t.amount, t.except_id,
        t.back_col1, t.back_col2, t.remark, t.status, t.sort, t.eps_id,
        t.del_flag, t.create_by, t.create_time, t.update_by, t.update_time, t.tenant_id
        """;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarFeeRecord>> QueryAsync(CarFeeRecordQuery query, CancellationToken cancellationToken = default)
    {
        var parts = CarFeeRecordSqlBuilder.Build(query);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + " " + parts.FromSql + " " + parts.WhereSql + " ORDER BY t.create_time DESC, t.id";
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarFeeRecord> Rows, long Total)> QueryPageAsync(CarFeeRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = CarFeeRecordSqlBuilder.Build(query);
        var size = Math.Clamp(pageSize, 1, 200);
        var offset = checked((long)(Math.Max(1, pageNum) - 1) * size);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(1) " + parts.FromSql + " " + parts.WhereSql;
        AddParameters(countCommand, parts.Parameters);
        var total = Convert.ToInt64(await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L, CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + " " + parts.FromSql + " " + parts.WhereSql +
            " ORDER BY t.create_time DESC, t.id LIMIT @pageSize OFFSET @offset";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@pageSize", size);
        AddParameter(command, "@offset", offset);
        return (await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false), total);
    }

    /// <inheritdoc/>
    public async Task<CarFeeRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + " FROM car_fee_record t WHERE t.id = @id LIMIT 1";
        AddParameter(command, "@id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<string> SaveAsync(CarFeeRecord item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        var isUpdate = !string.IsNullOrWhiteSpace(item.Id);
        if (!isUpdate && string.IsNullOrWhiteSpace(item.ExceptId))
            throw new ArgumentException("新增收费记录必须提供关联异常流水 ID（exceptId）。", nameof(item));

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
                command.CommandText = "UPDATE car_fee_record SET " +
                    string.Join(", ", values.Keys.Select(key => key + " = @" + key)) +
                    " WHERE id = @id AND del_flag = '0'";
                AddParameters(command, values);
                AddParameter(command, "@id", item.Id!);
                if (await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 0)
                    throw new KeyNotFoundException("收费记录不存在或已删除。");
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
                command.CommandText = "INSERT INTO car_fee_record (" + string.Join(", ", columns) + ") VALUES (" +
                    string.Join(", ", columns.Select(column => "@" + column)) + ")";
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
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多处理 500 条收费关联记录。");

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var placeholders = new List<string>();
        for (var index = 0; index < normalized.Length; index++)
        {
            var name = "@id" + index;
            placeholders.Add(name);
            AddParameter(command, name, normalized[index]);
        }
        command.CommandText = "UPDATE car_fee_record SET del_flag = '1', update_time = @updateTime " +
            "WHERE del_flag = '0' AND id IN (" + string.Join(", ", placeholders) + ")";
        AddParameter(command, "@updateTime", ChinaLocalNow());
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string, object?> ToDatabaseValues(CarFeeRecord item)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["car_id"] = item.CarId, ["car_no"] = item.CarNo, ["car_type"] = item.CarType,
            ["car_vehicle"] = item.CarVehicle, ["in_station_id"] = item.InStationId,
            ["in_station"] = item.InStation, ["in_time"] = item.InTime?.ToDateTime(TimeOnly.MinValue),
            ["out_station_id"] = item.OutStationId, ["out_station"] = item.OutStation,
            ["out_time"] = item.OutTime?.ToDateTime(TimeOnly.MinValue), ["charge_type"] = item.ChargeType,
            ["amount"] = item.Amount, ["except_id"] = item.ExceptId, ["back_col1"] = item.BackCol1,
            ["back_col2"] = item.BackCol2, ["remark"] = item.Remark, ["status"] = item.Status,
            ["sort"] = item.Sort, ["eps_id"] = item.EpsId, ["del_flag"] = item.DelFlag,
            ["create_by"] = item.CreateBy, ["create_time"] = item.CreateTime,
            ["update_by"] = item.UpdateBy, ["update_time"] = item.UpdateTime, ["tenant_id"] = item.TenantId
        };
        foreach (var key in values.Where(pair => pair.Value is null).Select(pair => pair.Key).ToArray())
            values.Remove(key);
        return values;
    }

    private static async Task<IReadOnlyList<CarFeeRecord>> ReadRowsAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<CarFeeRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) rows.Add(Map(reader));
        return rows;
    }

    private static CarFeeRecord Map(DbDataReader reader) => new()
    {
        Id = ReadString(reader, "id"), CarId = ReadString(reader, "car_id"),
        CarNo = ReadString(reader, "car_no"), CarType = ReadString(reader, "car_type"),
        CarVehicle = ReadString(reader, "car_vehicle"), InStationId = ReadString(reader, "in_station_id"),
        InStation = ReadString(reader, "in_station"), InTime = ReadDateOnly(reader, "in_time"),
        OutStationId = ReadString(reader, "out_station_id"), OutStation = ReadString(reader, "out_station"),
        OutTime = ReadDateOnly(reader, "out_time"), ChargeType = ReadString(reader, "charge_type"),
        Amount = ReadDecimal(reader, "amount"), ExceptId = ReadString(reader, "except_id"),
        BackCol1 = ReadString(reader, "back_col1"), BackCol2 = ReadString(reader, "back_col2"),
        Remark = ReadString(reader, "remark"), Status = ReadString(reader, "status"),
        Sort = ReadInt(reader, "sort"), EpsId = ReadLong(reader, "eps_id"),
        DelFlag = ReadString(reader, "del_flag"), CreateBy = ReadLong(reader, "create_by"),
        CreateTime = ReadDateTime(reader, "create_time"), UpdateBy = ReadLong(reader, "update_by"),
        UpdateTime = ReadDateTime(reader, "update_time"), TenantId = ReadLong(reader, "tenant_id")
    };

    private static string? ReadString(DbDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToString(reader[name], CultureInfo.InvariantCulture);
    private static int? ReadInt(DbDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToInt32(reader[name], CultureInfo.InvariantCulture);
    private static long? ReadLong(DbDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToInt64(reader[name], CultureInfo.InvariantCulture);
    private static decimal? ReadDecimal(DbDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToDecimal(reader[name], CultureInfo.InvariantCulture);
    private static DateOnly? ReadDateOnly(DbDataReader reader, string name) => reader[name] is DBNull ? null : DateOnly.FromDateTime(Convert.ToDateTime(reader[name], CultureInfo.InvariantCulture));
    private static DateTime? ReadDateTime(DbDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToDateTime(reader[name], CultureInfo.InvariantCulture);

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
