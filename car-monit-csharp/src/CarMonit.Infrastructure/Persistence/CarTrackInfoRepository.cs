/*
 * @description 通过参数化 ADO.NET SQL 维护管理库 car_track_info 轨迹记录，不读写轨迹事实表。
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

/// <summary>车辆轨迹管理记录仓储。</summary>
/// <param name="connectionFactory">管理 MySQL 连接工厂。</param>
public sealed class CarTrackInfoRepository(IDbConnectionFactory connectionFactory) : ICarTrackInfoRepository
{
    private const string ListColumns = """
        t.id, t.car_id, t.car_no, t.longitude, t.latitude, t.device_type, t.device_no,
        t.lane_no, t.snap_time, t.receive_time, t.snap_pic, t.road_section_id,
        t.road_section_name, t.track_id, t.back_col1, t.back_col2, t.remark, t.status,
        t.sort, t.eps_id, t.del_flag, t.create_by, t.create_time, t.update_by,
        t.update_time, t.tenant_id
        """;
    private const string DetailColumns = ListColumns + ", t.track_josn";

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarTrackInfo>> QueryAsync(CarTrackInfoQuery query, CancellationToken cancellationToken = default)
    {
        var parts = CarTrackInfoSqlBuilder.Build(query);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + ListColumns + " " + parts.FromSql + " " + parts.WhereSql + " ORDER BY t.create_time, t.id";
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, false, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarTrackInfo> Rows, long Total)> QueryPageAsync(
        CarTrackInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = CarTrackInfoSqlBuilder.Build(query);
        var size = Math.Clamp(pageSize, 1, 200);
        var offset = checked((long)(Math.Max(1, pageNum) - 1) * size);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(1) " + parts.FromSql + " " + parts.WhereSql;
        AddParameters(countCommand, parts.Parameters);
        var total = Convert.ToInt64(await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L, CultureInfo.InvariantCulture);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + ListColumns + " " + parts.FromSql + " " + parts.WhereSql +
            " ORDER BY t.create_time, t.id LIMIT @pageSize OFFSET @offset";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@pageSize", size);
        AddParameter(command, "@offset", offset);
        return (await ReadRowsAsync(command, false, cancellationToken).ConfigureAwait(false), total);
    }

    /// <inheritdoc/>
    public async Task<CarTrackInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + DetailColumns + " FROM car_track_info t WHERE t.id = @id LIMIT 1";
        AddParameter(command, "@id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader, true) : null;
    }

    /// <inheritdoc/>
    public async Task<string> SaveAsync(CarTrackInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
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
                command.CommandText = "UPDATE car_track_info SET " +
                    string.Join(", ", values.Keys.Select(key => key + " = @" + key)) +
                    " WHERE id = @id AND del_flag = '0'";
                AddParameters(command, values);
                AddParameter(command, "@id", item.Id);
                if (await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 0)
                    throw new KeyNotFoundException("轨迹管理记录不存在或已删除。");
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
                command.CommandText = "INSERT INTO car_track_info (" + string.Join(", ", columns) +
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
        var normalized = ids.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多处理 500 条轨迹管理记录。");
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var placeholders = new List<string>();
        for (var index = 0; index < normalized.Length; index++)
        {
            var name = "@id" + index;
            placeholders.Add(name);
            AddParameter(command, name, normalized[index]);
        }
        command.CommandText = "UPDATE car_track_info SET del_flag = '1', update_time = @updateTime WHERE del_flag = '0' AND id IN (" +
            string.Join(", ", placeholders) + ")";
        AddParameter(command, "@updateTime", ChinaLocalNow());
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string, object?> ToDatabaseValues(CarTrackInfo item)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["car_id"] = item.CarId, ["car_no"] = item.CarNo, ["longitude"] = item.Longitude, ["latitude"] = item.Latitude,
            ["device_type"] = item.DeviceType, ["device_no"] = item.DeviceNo, ["lane_no"] = item.LaneNo,
            ["snap_time"] = item.SnapTime, ["receive_time"] = item.ReceiveTime, ["snap_pic"] = item.SnapPic,
            ["road_section_id"] = item.RoadSectionId, ["road_section_name"] = item.RoadSectionName,
            ["track_id"] = item.TrackId, ["track_josn"] = item.TrackJosn,
            ["back_col1"] = item.BackCol1, ["back_col2"] = item.BackCol2, ["remark"] = item.Remark,
            ["status"] = item.Status, ["sort"] = item.Sort, ["eps_id"] = item.EpsId, ["del_flag"] = item.DelFlag,
            ["create_by"] = item.CreateBy, ["create_time"] = item.CreateTime, ["update_by"] = item.UpdateBy,
            ["update_time"] = item.UpdateTime, ["tenant_id"] = item.TenantId
        };
        foreach (var key in values.Where(pair => pair.Value is null).Select(pair => pair.Key).ToArray()) values.Remove(key);
        return values;
    }

    private static async Task<IReadOnlyList<CarTrackInfo>> ReadRowsAsync(DbCommand command, bool includeTrackJson, CancellationToken cancellationToken)
    {
        var rows = new List<CarTrackInfo>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) rows.Add(Map(reader, includeTrackJson));
        return rows;
    }

    private static CarTrackInfo Map(DbDataReader reader, bool includeTrackJson) => new()
    {
        Id = ReadString(reader, "id"), CarId = ReadString(reader, "car_id"), CarNo = ReadString(reader, "car_no"),
        Longitude = ReadString(reader, "longitude"), Latitude = ReadString(reader, "latitude"),
        DeviceType = ReadString(reader, "device_type"), DeviceNo = ReadString(reader, "device_no"),
        LaneNo = ReadString(reader, "lane_no"), SnapTime = ReadDateTime(reader, "snap_time"),
        ReceiveTime = ReadDateTime(reader, "receive_time"), SnapPic = ReadString(reader, "snap_pic"),
        RoadSectionId = ReadString(reader, "road_section_id"), RoadSectionName = ReadString(reader, "road_section_name"),
        TrackId = ReadString(reader, "track_id"), TrackJosn = includeTrackJson ? ReadString(reader, "track_josn") : null,
        BackCol1 = ReadString(reader, "back_col1"), BackCol2 = ReadString(reader, "back_col2"),
        Remark = ReadString(reader, "remark"), Status = ReadString(reader, "status"), Sort = ReadInt(reader, "sort"),
        EpsId = ReadLong(reader, "eps_id"), DelFlag = ReadString(reader, "del_flag"), CreateBy = ReadLong(reader, "create_by"),
        CreateTime = ReadDateTime(reader, "create_time"), UpdateBy = ReadLong(reader, "update_by"),
        UpdateTime = ReadDateTime(reader, "update_time"), TenantId = ReadLong(reader, "tenant_id")
    };

    private static string? ReadString(DbDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToString(reader[name], CultureInfo.InvariantCulture);
    private static int? ReadInt(DbDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToInt32(reader[name], CultureInfo.InvariantCulture);
    private static long? ReadLong(DbDataReader reader, string name) => reader[name] is DBNull ? null : Convert.ToInt64(reader[name], CultureInfo.InvariantCulture);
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
