using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>通过参数化 ADO.NET SQL 访问 MySQL car_route_detail。</summary>
/// <param name="connectionFactory">后台管理 MySQL 连接工厂。</param>
/// <remarks>本表只保存路线维度的最后/下一通行快照；不访问或缓存 zdata_trail_tracks 轨迹明细。</remarks>
public sealed class CarRouteDetailRepository(IDbConnectionFactory connectionFactory) : ICarRouteDetailRepository
{
    private const string Columns = """
        t.id, t.route_id, t.car_id, t.car_no, t.data_source, t.data_source_name,
        t.last_pass_time, t.last_pass_picture, t.last_pass_type, t.last_pass_address,
        t.last_pass_longitude, t.last_pass_latitude, t.last_pass_cardirection,
        t.road_section_id, t.road_section_name, t.next_pass_time, t.next_pass_type,
        t.next_pass_address, t.next_pass_longitude, t.next_pass_latitude,
        t.org_id, t.org_name, t.back_col1, t.back_col2, t.remark, t.status, t.sort,
        t.eps_id, t.del_flag, t.create_by, t.create_time, t.update_by, t.update_time, t.tenant_id
        """;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarRouteDetail>> QueryAsync(CarRouteDetailQuery query, CancellationToken cancellationToken = default)
    {
        var parts = CarRouteDetailSqlBuilder.Build(query);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + " " + parts.FromSql + " " + parts.WhereSql +
            " ORDER BY t.create_time DESC, t.id";
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarRouteDetail> Rows, long Total)> QueryPageAsync(
        CarRouteDetailQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = CarRouteDetailSqlBuilder.Build(query);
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
    public async Task<CarRouteDetail?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + " FROM car_route_detail t WHERE t.id = @id LIMIT 1";
        AddParameter(command, "@id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarRouteDetail item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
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
                command.CommandText = "UPDATE car_route_detail SET " +
                    string.Join(", ", values.Keys.Select(key => key + " = @" + key)) +
                    " WHERE id = @id AND del_flag = '0'";
                AddParameters(command, values);
                AddParameter(command, "@id", item.Id);
                if (await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 0)
                    throw new KeyNotFoundException("常用路线明细不存在或已删除。");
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
                command.CommandText = "INSERT INTO car_route_detail (" + string.Join(", ", columns) +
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
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多处理 500 条路线明细。");

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var placeholders = new List<string>();
        for (var index = 0; index < normalized.Length; index++)
        {
            var name = "@id" + index;
            placeholders.Add(name);
            AddParameter(command, name, normalized[index]);
        }
        command.CommandText = "UPDATE car_route_detail SET del_flag = '1', update_time = @updateTime " +
            "WHERE del_flag = '0' AND id IN (" + string.Join(", ", placeholders) + ")";
        AddParameter(command, "@updateTime", ChinaLocalNow());
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string, object?> ToDatabaseValues(CarRouteDetail item)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["route_id"] = item.RouteId, ["car_id"] = item.CarId, ["car_no"] = item.CarNo,
            ["data_source"] = item.DataSource, ["data_source_name"] = item.DataSourceName,
            ["last_pass_time"] = item.LastPassTime?.ToDateTime(TimeOnly.MinValue),
            ["last_pass_picture"] = item.LastPassPicture, ["last_pass_type"] = item.LastPassType,
            ["last_pass_address"] = item.LastPassAddress, ["last_pass_longitude"] = item.LastPassLongitude,
            ["last_pass_latitude"] = item.LastPassLatitude, ["last_pass_cardirection"] = item.LastPassCardirection,
            ["road_section_id"] = item.RoadSectionId, ["road_section_name"] = item.RoadSectionName,
            ["next_pass_time"] = item.NextPassTime?.ToDateTime(TimeOnly.MinValue),
            ["next_pass_type"] = item.NextPassType, ["next_pass_address"] = item.NextPassAddress,
            ["next_pass_longitude"] = item.NextPassLongitude, ["next_pass_latitude"] = item.NextPassLatitude,
            ["org_id"] = item.OrgId, ["org_name"] = item.OrgName, ["back_col1"] = item.BackCol1,
            ["back_col2"] = item.BackCol2, ["remark"] = item.Remark, ["status"] = item.Status,
            ["sort"] = item.Sort, ["eps_id"] = item.EpsId, ["del_flag"] = item.DelFlag,
            ["create_by"] = item.CreateBy, ["create_time"] = item.CreateTime,
            ["update_by"] = item.UpdateBy, ["update_time"] = item.UpdateTime, ["tenant_id"] = item.TenantId
        };
        foreach (var key in values.Where(pair => pair.Value is null).Select(pair => pair.Key).ToArray())
            values.Remove(key);
        return values;
    }

    private static async Task<IReadOnlyList<CarRouteDetail>> ReadRowsAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<CarRouteDetail>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) rows.Add(Map(reader));
        return rows;
    }

    private static CarRouteDetail Map(DbDataReader reader) => new()
    {
        Id = ReadString(reader, "id"), RouteId = ReadString(reader, "route_id"),
        CarId = ReadString(reader, "car_id"), CarNo = ReadString(reader, "car_no"),
        DataSource = ReadString(reader, "data_source"), DataSourceName = ReadString(reader, "data_source_name"),
        LastPassTime = ReadDateOnly(reader, "last_pass_time"), LastPassPicture = ReadString(reader, "last_pass_picture"),
        LastPassType = ReadString(reader, "last_pass_type"), LastPassAddress = ReadString(reader, "last_pass_address"),
        LastPassLongitude = ReadString(reader, "last_pass_longitude"), LastPassLatitude = ReadString(reader, "last_pass_latitude"),
        LastPassCardirection = ReadString(reader, "last_pass_cardirection"), RoadSectionId = ReadString(reader, "road_section_id"),
        RoadSectionName = ReadString(reader, "road_section_name"), NextPassTime = ReadDateOnly(reader, "next_pass_time"),
        NextPassType = ReadString(reader, "next_pass_type"), NextPassAddress = ReadString(reader, "next_pass_address"),
        NextPassLongitude = ReadString(reader, "next_pass_longitude"), NextPassLatitude = ReadString(reader, "next_pass_latitude"),
        OrgId = ReadString(reader, "org_id"), OrgName = ReadString(reader, "org_name"),
        BackCol1 = ReadString(reader, "back_col1"), BackCol2 = ReadString(reader, "back_col2"),
        Remark = ReadString(reader, "remark"), Status = ReadString(reader, "status"), Sort = ReadInt(reader, "sort"),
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
    private static DateOnly? ReadDateOnly(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : DateOnly.FromDateTime(Convert.ToDateTime(reader[name], CultureInfo.InvariantCulture));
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
