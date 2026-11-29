/*
 * @description 通过参数化 ADO.NET SQL 维护 car_suspicious 当前/历史候选记录。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>可疑车辆主档 MySQL 仓储。</summary>
/// <param name="connectionFactory">后台管理 MySQL 连接工厂。</param>
/// <remarks>不读取 zdata_trail_tracks，也不生成轨迹点；历史轨迹仅在 API 数据层回源。</remarks>
public sealed class CarSuspiciousRepository(IDbConnectionFactory connectionFactory) : ICarSuspiciousRepository
{
    private const string ListColumns = """
        t.id, t.plate_color, t.car_no, t.car_type, t.car_vehicle, t.car_num, t.pass_type,
        t.in_station_id, t.in_station, t.in_time, t.out_station_id, t.out_station, t.out_time,
        t.gantry_station_id, t.gantryt_station, t.gantry_time, t.file_ids,
        t.out_gantry_station_id, t.out_gantryt_station, t.out_gantry_time, t.out_file_ids,
        t.escaped_type, t.escaped_type_name, t.escaped_num, t.is_except, t.except_remark,
        t.except_file_ids, t.check_status, t.org_id, t.org_name, t.is_white, t.white_remark,
        t.white_file_ids, t.road_code, t.road_name, t.section_code, t.section_name,
        t.track_id, t.back_col1, t.back_col2, t.remark, t.status, t.create_time
        """;

    private const string DetailColumns = ListColumns + ", t.track_josn";

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarSuspicious>> QueryAsync(
        CarSuspiciousQuery query, CancellationToken cancellationToken = default)
    {
        var parts = CarSuspiciousSqlBuilder.Build(query);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + ListColumns + " " + parts.FromSql + " " + parts.WhereSql + " " + parts.OrderBySql;
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, false, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryPageAsync(
        CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = CarSuspiciousSqlBuilder.Build(query);
        var safePage = Math.Max(1, pageNum);
        var safeSize = Math.Clamp(pageSize, 1, 200);
        var offset = checked((long)(safePage - 1) * safeSize);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(1) " + parts.FromSql + " " + parts.WhereSql;
        AddParameters(countCommand, parts.Parameters);
        var total = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
            CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + ListColumns + " " + parts.FromSql + " " + parts.WhereSql + " " +
            parts.OrderBySql + " LIMIT @pageSize OFFSET @offset";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@pageSize", safeSize);
        AddParameter(command, "@offset", offset);
        return (await ReadRowsAsync(command, false, cancellationToken).ConfigureAwait(false), total);
    }

    /// <inheritdoc/>
    public async Task<CarSuspicious?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        await FindByIdCoreAsync("car_suspicious", id, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarSuspicious>> QueryHistoryAsync(
        CarSuspiciousQuery query, CancellationToken cancellationToken = default)
    {
        var parts = CarSuspiciousSqlBuilder.Build(query, history: true);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + ListColumns + " " + parts.FromSql + " " + parts.WhereSql + " " + parts.OrderBySql;
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, false, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryHistoryPageAsync(
        CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = CarSuspiciousSqlBuilder.Build(query, history: true);
        var size = Math.Clamp(pageSize, 1, 200);
        var offset = checked((long)(Math.Max(1, pageNum) - 1) * size);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(1) " + parts.FromSql + " " + parts.WhereSql;
        AddParameters(countCommand, parts.Parameters);
        var total = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
            CultureInfo.InvariantCulture);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + ListColumns + " " + parts.FromSql + " " + parts.WhereSql +
            " " + parts.OrderBySql + " LIMIT @pageSize OFFSET @offset";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@pageSize", size);
        AddParameter(command, "@offset", offset);
        return (await ReadRowsAsync(command, false, cancellationToken).ConfigureAwait(false), total);
    }

    /// <inheritdoc/>
    public async Task<CarSuspicious?> FindHistoryByIdAsync(string id, CancellationToken cancellationToken = default) =>
        await FindByIdCoreAsync("car_suspicious_back", id, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarSuspicious>> QueryTop10Async(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.car_no, t.car_type, t.escaped_type, t.section_name
            FROM car_suspicious t
            WHERE t.del_flag = '0' AND t.is_except = '1' AND t.check_status = '1'
            ORDER BY t.create_time DESC, t.id
            LIMIT 10
            """;
        var rows = new List<CarSuspicious>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(new CarSuspicious
            {
                CarNo = ReadString(reader, "car_no"),
                CarType = ReadString(reader, "car_type"),
                EscapedType = ReadString(reader, "escaped_type"),
                SectionName = ReadString(reader, "section_name")
            });
        }

        return rows;
    }

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarSuspicious item, long userId, long? epsId, long? tenantId,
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
                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = "UPDATE car_suspicious SET " +
                    string.Join(", ", values.Keys.Select(key => key + " = @" + key)) +
                    " WHERE id = @id AND del_flag = '0'";
                AddParameters(command, values);
                AddParameter(command, "@id", item.Id);
                if (await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 0)
                {
                    throw new KeyNotFoundException("可疑车辆记录不存在或已删除。");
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
                item.IsExcept ??= "1";
                item.CheckStatus ??= "0";
                item.Status ??= "0";
                var values = ToDatabaseValues(item);
                values["id"] = item.Id;
                values["del_flag"] = item.DelFlag;
                values["create_by"] = userId;
                values["create_time"] = now;
                values["update_by"] = userId;
                values["update_time"] = now;
                values["eps_id"] = epsId;
                values["tenant_id"] = tenantId;
                var columns = values.Keys.ToArray();
                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = "INSERT INTO car_suspicious (" + string.Join(", ", columns) +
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
    public async Task<int> SoftDeleteAsync(
        IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0)
        {
            return 0;
        }

        if (normalized.Length > 500)
        {
            throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 条可疑车辆记录。");
        }

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var placeholders = new List<string>();
        for (var index = 0; index < normalized.Length; index++)
        {
            var name = "@id" + index;
            placeholders.Add(name);
            AddParameter(command, name, normalized[index]);
        }
        command.CommandText = "UPDATE car_suspicious SET del_flag = '1' " +
            "WHERE id IN (" + string.Join(", ", placeholders) + ")";
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<CarSuspicious?> FindByIdCoreAsync(
        string table, string id, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (table is not ("car_suspicious" or "car_suspicious_back"))
        {
            throw new ArgumentOutOfRangeException(nameof(table));
        }

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + DetailColumns + " FROM " + table + " t WHERE t.id = @id LIMIT 1";
        AddParameter(command, "@id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader, true) : null;
    }

    private static Dictionary<string, object?> ToDatabaseValues(CarSuspicious item)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["plate_color"] = item.PlateColor, ["car_no"] = item.CarNo,
            ["car_type"] = item.CarType, ["car_vehicle"] = item.CarVehicle,
            ["car_num"] = item.CarNum, ["pass_type"] = item.PassType,
            ["in_station_id"] = item.InStationId, ["in_station"] = item.InStation, ["in_time"] = item.InTime,
            ["out_station_id"] = item.OutStationId, ["out_station"] = item.OutStation, ["out_time"] = item.OutTime,
            ["gantry_station_id"] = item.GantryStationId, ["gantryt_station"] = item.GantrytStation,
            ["gantry_time"] = item.GantryTime, ["file_ids"] = item.FileIds,
            ["out_gantry_station_id"] = item.OutGantryStationId, ["out_gantryt_station"] = item.OutGantrytStation,
            ["out_gantry_time"] = item.OutGantryTime, ["out_file_ids"] = item.OutFileIds,
            ["escaped_type"] = item.EscapedType, ["escaped_type_name"] = item.EscapedTypeName,
            ["escaped_num"] = item.EscapedNum, ["is_except"] = item.IsExcept,
            ["except_remark"] = item.ExceptRemark, ["except_file_ids"] = item.ExceptFileIds,
            ["check_status"] = item.CheckStatus, ["org_id"] = item.OrgId, ["org_name"] = item.OrgName,
            ["is_white"] = item.IsWhite, ["white_remark"] = item.WhiteRemark,
            ["white_file_ids"] = item.WhiteFileIds, ["road_code"] = item.RoadCode,
            ["road_name"] = item.RoadName, ["section_code"] = item.SectionCode,
            ["section_name"] = item.SectionName, ["track_id"] = item.TrackId,
            ["track_josn"] = item.TrackJosn, ["track_names"] = item.TrackNames,
            ["back_col1"] = item.BackCol1, ["back_col2"] = item.BackCol2,
            ["remark"] = item.Remark, ["status"] = item.Status, ["sort"] = item.Sort,
            ["eps_id"] = item.EpsId, ["del_flag"] = item.DelFlag,
            ["create_by"] = item.CreateBy, ["create_time"] = item.CreateTime,
            ["update_by"] = item.UpdateBy, ["update_time"] = item.UpdateTime,
            ["tenant_id"] = item.TenantId
        };
        foreach (var key in values.Where(pair => pair.Value is null).Select(pair => pair.Key).ToArray())
        {
            values.Remove(key);
        }
        return values;
    }

    private static async Task<IReadOnlyList<CarSuspicious>> ReadRowsAsync(
        DbCommand command, bool includeTrackJson, CancellationToken cancellationToken)
    {
        var rows = new List<CarSuspicious>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(Map(reader, includeTrackJson));
        }
        return rows;
    }

    private static CarSuspicious Map(DbDataReader reader, bool includeTrackJson) => new()
    {
        Id = ReadString(reader, "id"), PlateColor = ReadString(reader, "plate_color"),
        CarNo = ReadString(reader, "car_no"), CarType = ReadString(reader, "car_type"),
        CarVehicle = ReadString(reader, "car_vehicle"), CarNum = ReadLong(reader, "car_num"),
        PassType = ReadString(reader, "pass_type"), InStationId = ReadString(reader, "in_station_id"),
        InStation = ReadString(reader, "in_station"), InTime = ReadDateTime(reader, "in_time"),
        OutStationId = ReadString(reader, "out_station_id"), OutStation = ReadString(reader, "out_station"),
        OutTime = ReadDateTime(reader, "out_time"), GantryStationId = ReadString(reader, "gantry_station_id"),
        GantrytStation = ReadString(reader, "gantryt_station"), GantryTime = ReadDateTime(reader, "gantry_time"),
        FileIds = ReadString(reader, "file_ids"), OutGantryStationId = ReadString(reader, "out_gantry_station_id"),
        OutGantrytStation = ReadString(reader, "out_gantryt_station"), OutGantryTime = ReadDateTime(reader, "out_gantry_time"),
        OutFileIds = ReadString(reader, "out_file_ids"), EscapedType = ReadString(reader, "escaped_type"),
        EscapedTypeName = ReadString(reader, "escaped_type_name"), EscapedNum = ReadLong(reader, "escaped_num"),
        IsExcept = ReadString(reader, "is_except"), ExceptRemark = ReadString(reader, "except_remark"),
        ExceptFileIds = ReadString(reader, "except_file_ids"), CheckStatus = ReadString(reader, "check_status"),
        OrgId = ReadString(reader, "org_id"), OrgName = ReadString(reader, "org_name"),
        IsWhite = ReadString(reader, "is_white"), WhiteRemark = ReadString(reader, "white_remark"),
        WhiteFileIds = ReadString(reader, "white_file_ids"), RoadCode = ReadString(reader, "road_code"),
        RoadName = ReadString(reader, "road_name"), SectionCode = ReadString(reader, "section_code"),
        SectionName = ReadString(reader, "section_name"), TrackId = ReadString(reader, "track_id"),
        TrackJosn = includeTrackJson ? ReadString(reader, "track_josn") : null,
        BackCol1 = ReadString(reader, "back_col1"), BackCol2 = ReadString(reader, "back_col2"),
        Remark = ReadString(reader, "remark"), Status = ReadString(reader, "status"),
        CreateTime = ReadDateTime(reader, "create_time")
    };

    private static string? ReadString(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToString(reader[name], CultureInfo.InvariantCulture);
    private static long? ReadLong(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt64(reader[name], CultureInfo.InvariantCulture);
    private static int? ReadInt(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt32(reader[name], CultureInfo.InvariantCulture);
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
        foreach (var pair in values)
        {
            AddParameter(command, pair.Key, pair.Value ?? DBNull.Value);
        }
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
