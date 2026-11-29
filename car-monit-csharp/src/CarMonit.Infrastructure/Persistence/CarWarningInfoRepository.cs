using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>通过参数化 ADO.NET SQL 访问 MySQL car_warning_info 与 car_info。</summary>
/// <param name="connectionFactory">后台管理数据库连接工厂。</param>
public sealed class CarWarningInfoRepository(IDbConnectionFactory connectionFactory) : ICarWarningInfoRepository
{
    private const string Columns = """
        t.id, t.car_id, t.car_no, t.car_type, t.car_vehicle, t.car_num,
        t.in_station_id, t.in_station, t.in_time, t.gantry_station_id,
        t.gantryt_station, t.gantry_time, t.file_ids, t.next_pass_time,
        t.next_pass_type, t.next_pass_address, t.next_pass_longitude,
        t.next_pass_latitude, t.road_code, t.road_name, t.section_code,
        t.section_name, t.track_id, t.track_names, t.back_col1, t.back_col2,
        t.status, t.sort, t.eps_id, t.del_flag, t.create_by, t.create_time,
        t.update_by, t.update_time, t.tenant_id,
        c.escaped_type AS escaped_type, c.escaped_amount AS escaped_amount,
        c.plate_color AS plate_color
        """;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarWarningInfo>> QueryAsync(
        CarWarningInfoQuery query, CancellationToken cancellationToken = default)
    {
        var parts = CarWarningInfoSqlBuilder.Build(query);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {Columns}
            {parts.FromSql} {parts.WhereSql}
            ORDER BY t.gantry_time DESC, t.id
            """;
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarWarningInfo> Rows, long Total)> QueryPageAsync(
        CarWarningInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = CarWarningInfoSqlBuilder.Build(query);
        var size = Math.Clamp(pageSize, 1, 200);
        var offset = checked((long)(Math.Max(1, pageNum) - 1) * size);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = $"SELECT COUNT(1) {parts.FromSql} {parts.WhereSql}";
        AddParameters(countCommand, parts.Parameters);
        var total = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
            CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {Columns}
            {parts.FromSql} {parts.WhereSql}
            ORDER BY t.gantry_time DESC, t.id
            LIMIT @pageSize OFFSET @offset
            """;
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@pageSize", size);
        AddParameter(command, "@offset", offset);
        return (await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false), total);
    }

    /// <inheritdoc/>
    public async Task<CarWarningInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {Columns}, t.track_josn
            FROM car_warning_info t
            LEFT JOIN car_info c ON t.car_id = c.id
            WHERE t.id = @id LIMIT 1
            """;
        AddParameter(command, "@id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader, includeTrackJson: true) : null;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarWarningInfo>> QueryActiveTopAsync(
        string currentDate, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currentDate);
        var size = Math.Clamp(limit, 1, 100);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {Columns}
            FROM car_warning_info t
            INNER JOIN car_info c ON c.del_flag = '0' AND t.car_id = c.id AND c.status = '1'
            WHERE t.del_flag = '0' AND t.back_col1 = @currentDate
            ORDER BY t.gantry_time DESC, t.id
            LIMIT @limit
            """;
        AddParameter(command, "@currentDate", currentDate);
        AddParameter(command, "@limit", size);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarWarningInfo item, long userId, long? epsId, long? tenantId,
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
                command.CommandText = $"""
                    UPDATE car_warning_info
                    SET {string.Join(", ", values.Keys.Select(column => $"{column} = @{column}"))}
                    WHERE id = @id
                    """;
                AddParameters(command, values);
                AddParameter(command, "@id", item.Id);
                var affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                if (affected == 0) throw new KeyNotFoundException($"预警记录 {item.Id} 不存在。");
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
                    INSERT INTO car_warning_info ({string.Join(", ", columns)})
                    VALUES ({string.Join(", ", columns.Select(column => "@" + column))})
                    """;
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
        var normalized = ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 条预警记录。");
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var placeholders = new List<string>();
        for (var index = 0; index < normalized.Length; index++)
        {
            var name = $"@id{index}";
            placeholders.Add(name);
            AddParameter(command, name, normalized[index]);
        }
        command.CommandText = $"UPDATE car_warning_info SET del_flag = '1' WHERE id IN ({string.Join(", ", placeholders)})";
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> HardDeleteByTrackIdsAsync(
        IReadOnlyList<string> trackIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(trackIds);
        var normalized = trackIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(trackIds), "单次最多处理 500 个轨迹 ID。");
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var placeholders = new List<string>();
        for (var index = 0; index < normalized.Length; index++)
        {
            var name = $"@trackId{index}";
            placeholders.Add(name);
            AddParameter(command, name, normalized[index]);
        }
        command.CommandText = $"DELETE FROM car_warning_info WHERE track_id IN ({string.Join(", ", placeholders)})";
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string, object?> ToDatabaseValues(CarWarningInfo item)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["car_id"] = item.CarId, ["car_no"] = item.CarNo, ["car_type"] = item.CarType,
            ["car_vehicle"] = item.CarVehicle, ["car_num"] = item.CarNum,
            ["in_station_id"] = item.InStationId, ["in_station"] = item.InStation,
            ["in_time"] = item.InTime, ["gantry_station_id"] = item.GantryStationId,
            ["gantryt_station"] = item.GantrytStation, ["gantry_time"] = item.GantryTime,
            ["file_ids"] = item.FileIds, ["next_pass_time"] = item.NextPassTime,
            ["next_pass_type"] = item.NextPassType, ["next_pass_address"] = item.NextPassAddress,
            ["next_pass_longitude"] = item.NextPassLongitude, ["next_pass_latitude"] = item.NextPassLatitude,
            ["road_code"] = item.RoadCode, ["road_name"] = item.RoadName,
            ["section_code"] = item.SectionCode, ["section_name"] = item.SectionName,
            ["track_id"] = item.TrackId, ["track_josn"] = item.TrackJosn,
            ["track_names"] = item.TrackNames, ["back_col1"] = item.BackCol1,
            ["back_col2"] = item.BackCol2, ["status"] = item.Status, ["sort"] = item.Sort,
            ["eps_id"] = item.EpsId, ["del_flag"] = item.DelFlag, ["create_by"] = item.CreateBy,
            ["create_time"] = item.CreateTime, ["update_by"] = item.UpdateBy,
            ["update_time"] = item.UpdateTime, ["tenant_id"] = item.TenantId
        };
        foreach (var key in values.Where(pair => pair.Value is null).Select(pair => pair.Key).ToArray())
            values.Remove(key);
        return values;
    }

    private static async Task<IReadOnlyList<CarWarningInfo>> ReadRowsAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<CarWarningInfo>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) rows.Add(Map(reader));
        return rows;
    }

    private static CarWarningInfo Map(DbDataReader reader, bool includeTrackJson = false) => new()
    {
        Id = ReadString(reader, "id"), CarId = ReadString(reader, "car_id"),
        CarNo = ReadString(reader, "car_no"), CarType = ReadString(reader, "car_type"),
        CarVehicle = ReadString(reader, "car_vehicle"), CarNum = ReadInt(reader, "car_num"),
        InStationId = ReadString(reader, "in_station_id"), InStation = ReadString(reader, "in_station"),
        InTime = ReadDateTime(reader, "in_time"), GantryStationId = ReadString(reader, "gantry_station_id"),
        GantrytStation = ReadString(reader, "gantryt_station"), GantryTime = ReadDateTime(reader, "gantry_time"),
        FileIds = ReadString(reader, "file_ids"), NextPassTime = ReadDateTime(reader, "next_pass_time"),
        NextPassType = ReadString(reader, "next_pass_type"), NextPassAddress = ReadString(reader, "next_pass_address"),
        NextPassLongitude = ReadString(reader, "next_pass_longitude"), NextPassLatitude = ReadString(reader, "next_pass_latitude"),
        RoadCode = ReadString(reader, "road_code"), RoadName = ReadString(reader, "road_name"),
        SectionCode = ReadString(reader, "section_code"), SectionName = ReadString(reader, "section_name"),
        TrackId = ReadString(reader, "track_id"), TrackNames = ReadString(reader, "track_names"),
        TrackJosn = includeTrackJson ? ReadString(reader, "track_josn") : null,
        BackCol1 = ReadString(reader, "back_col1"), BackCol2 = ReadString(reader, "back_col2"),
        Status = ReadString(reader, "status"), Sort = ReadInt(reader, "sort"),
        EpsId = ReadLong(reader, "eps_id"), DelFlag = ReadString(reader, "del_flag"),
        CreateBy = ReadLong(reader, "create_by"), CreateTime = ReadDateTime(reader, "create_time"),
        UpdateBy = ReadLong(reader, "update_by"), UpdateTime = ReadDateTime(reader, "update_time"),
        TenantId = ReadLong(reader, "tenant_id"), EscapedType = ReadString(reader, "escaped_type"),
        EscapedAmount = ReadDecimal(reader, "escaped_amount"), PlateColor = ReadString(reader, "plate_color")
    };

    private static string? ReadString(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToString(reader[name], CultureInfo.InvariantCulture);
    private static int? ReadInt(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt32(reader[name], CultureInfo.InvariantCulture);
    private static long? ReadLong(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt64(reader[name], CultureInfo.InvariantCulture);
    private static decimal? ReadDecimal(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToDecimal(reader[name], CultureInfo.InvariantCulture);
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
