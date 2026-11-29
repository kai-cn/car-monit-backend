using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>使用参数化 ADO.NET SQL 访问 MySQL car_info。</summary>
/// <param name="connectionFactory">后台 MySQL 连接工厂。</param>
/// <remarks>车辆档案写入只操作管理库 car_info；车辆流水和轨迹事实仍由 car-monit-api 管理。</remarks>
public sealed class CarInfoRepository(IDbConnectionFactory connectionFactory) : ICarInfoRepository
{
    private const string SelectColumns = """
        t.id, t.car_no, t.car_type, t.car_vehicle, t.car_num, t.escaped_type,
        t.escaped_type_name, t.escaped_amount, t.escaped_num, t.return_amount,
        t.total_amount, t.charge_amount, t.dif_amount, t.auit_org_id, t.auit_org_name,
        t.is_white, t.white_remark, t.file_ids, t.brand, t.plate_color, t.plate_type,
        t.car_color, t.data_source, t.data_source_name, t.last_pass_time,
        t.last_pass_picture, t.last_pass_type, t.last_pass_address, t.last_pass_longitude,
        t.last_pass_latitude, t.last_pass_cardirection, t.road_section_id, t.section_code,
        t.road_section_name, t.next_pass_time, t.next_pass_type, t.next_pass_address,
        t.next_pass_longitude, t.next_pass_latitude, t.track_id, t.org_id, t.org_code,
        t.org_name, t.gantry_code, t.road_code, t.road_name, t.toll_code, t.toll_name,
        t.link_name, t.link_phone, t.fwqbm, t.fwqmc, t.back_col1, t.back_col2, t.remark,
        t.status, t.sort, t.eps_id, t.del_flag, t.create_by, t.create_time, t.update_by,
        t.update_time, t.tenant_id
        """;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarInfo>> QueryAsync(
        CarInfo query, CancellationToken cancellationToken = default)
    {
        var parts = CarInfoSqlBuilder.Build(query);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {SelectColumns}, CONCAT(sd.dept_name, ' ', su.nick_name) AS create_info
            {parts.FromSql}
            {parts.WhereSql}
            ORDER BY t.create_time DESC, t.id
            """;
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarInfo> Rows, long Total)> QueryPageAsync(
        CarInfo query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = CarInfoSqlBuilder.Build(query);
        var safePage = Math.Max(1, pageNum);
        var safeSize = Math.Clamp(pageSize, 1, 200);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = $"SELECT COUNT(1) {parts.FromSql} {parts.WhereSql}";
        AddParameters(countCommand, parts.Parameters);
        var countValue = await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        var total = Convert.ToInt64(countValue ?? 0L, CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {SelectColumns}, CONCAT(sd.dept_name, ' ', su.nick_name) AS create_info
            {parts.FromSql}
            {parts.WhereSql}
            ORDER BY t.create_time DESC, t.id
            LIMIT @pageSize OFFSET @offset
            """;
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@pageSize", safeSize);
        AddParameter(command, "@offset", checked((long)(safePage - 1) * safeSize));
        var rows = await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
        return (rows, total);
    }

    /// <inheritdoc/>
    public async Task<CarInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {SelectColumns}, t.track_josn,
                   CONCAT(sd.dept_name, ' ', su.nick_name) AS create_info
            FROM car_info t
            LEFT JOIN sys_user su ON su.user_id = t.create_by
            LEFT JOIN sys_dept sd ON sd.dept_id = t.eps_id
            WHERE t.id = @id AND t.del_flag = '0'
            LIMIT 1
            """;
        AddParameter(command, "@id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<CarInfoSaveResult> SaveAsync(
        CarInfo item, long userId, long? epsId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (string.IsNullOrWhiteSpace(item.CarNo))
        {
            throw new ArgumentException("车牌号不能为空。", nameof(item));
        }

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);

        try
        {
            var duplicateSql = string.IsNullOrWhiteSpace(item.Id)
                ? "SELECT id FROM car_info WHERE del_flag = '0' AND car_no = @carNo LIMIT 1 FOR UPDATE"
                : "SELECT id FROM car_info WHERE del_flag = '0' AND car_no = @carNo AND id <> @id LIMIT 1 FOR UPDATE";
            await using var duplicateCommand = connection.CreateCommand();
            duplicateCommand.Transaction = transaction;
            duplicateCommand.CommandText = duplicateSql;
            AddParameter(duplicateCommand, "@carNo", item.CarNo);
            if (!string.IsNullOrWhiteSpace(item.Id))
            {
                AddParameter(duplicateCommand, "@id", item.Id);
            }

            var duplicate = await duplicateCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if (duplicate is not null and not DBNull)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return new CarInfoSaveResult(CarInfoSaveStatus.DuplicatePlate, item.Id);
            }

            var now = ChinaLocalNow();
            if (!string.IsNullOrWhiteSpace(item.Id))
            {
                var values = ToDatabaseValues(item);
                values["update_by"] = userId;
                values["update_time"] = now;
                var assignments = values.Keys.Select(column => $"{column} = @{column}").ToArray();
                await using var updateCommand = connection.CreateCommand();
                updateCommand.Transaction = transaction;
                updateCommand.CommandText = $"""
                    UPDATE car_info SET {string.Join(", ", assignments)}
                    WHERE id = @id AND del_flag = '0'
                    """;
                foreach (var (column, value) in values)
                {
                    AddParameter(updateCommand, $"@{column}", value ?? DBNull.Value);
                }
                AddParameter(updateCommand, "@id", item.Id);
                var updated = await updateCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return updated > 0
                    ? new CarInfoSaveResult(CarInfoSaveStatus.Saved, item.Id)
                    : new CarInfoSaveResult(CarInfoSaveStatus.NotFound, item.Id);
            }

            item.Id = Guid.NewGuid().ToString("N");
            item.DelFlag = "0";
            item.CreateBy = userId;
            item.EpsId = epsId;
            item.CreateTime = now;
            item.UpdateBy = userId;
            item.UpdateTime = now;
            item.EscapedAmount ??= 0m;
            item.IsWhite ??= "0";
            item.Status ??= "0";

            var insertValues = ToDatabaseValues(item);
            insertValues["id"] = item.Id;
            insertValues["del_flag"] = item.DelFlag;
            insertValues["create_by"] = userId;
            insertValues["create_time"] = now;
            insertValues["update_by"] = userId;
            insertValues["update_time"] = now;
            insertValues["eps_id"] = epsId;
            var columns = insertValues.Keys.ToArray();
            await using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = $"""
                INSERT INTO car_info ({string.Join(", ", columns)})
                VALUES ({string.Join(", ", columns.Select(column => "@" + column))})
                """;
            foreach (var (column, value) in insertValues)
            {
                AddParameter(insertCommand, $"@{column}", value ?? DBNull.Value);
            }

            await insertCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new CarInfoSaveResult(CarInfoSaveStatus.Saved, item.Id);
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
        var distinctIds = ids.Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal).ToArray();
        if (distinctIds.Length == 0)
        {
            return 0;
        }

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var placeholders = new List<string>(distinctIds.Length);
        for (var index = 0; index < distinctIds.Length; index++)
        {
            var name = $"@id{index}";
            placeholders.Add(name);
            AddParameter(command, name, distinctIds[index]);
        }

        command.CommandText = $"""
            UPDATE car_info
            SET del_flag = '1', update_time = @updateTime
            WHERE del_flag = '0' AND id IN ({string.Join(", ", placeholders)})
            """;
        AddParameter(command, "@updateTime", ChinaLocalNow());
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string, object?> ToDatabaseValues(CarInfo item)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["car_no"] = item.CarNo,
            ["car_type"] = item.CarType,
            ["car_vehicle"] = item.CarVehicle,
            ["car_num"] = item.CarNum,
            ["escaped_type"] = item.EscapedType,
            ["escaped_type_name"] = item.EscapedTypeName,
            ["escaped_amount"] = item.EscapedAmount,
            ["escaped_num"] = item.EscapedNum,
            ["return_amount"] = item.ReturnAmount,
            ["total_amount"] = item.TotalAmount,
            ["charge_amount"] = item.ChargeAmount,
            ["dif_amount"] = item.DifAmount,
            ["auit_org_id"] = item.AuitOrgId,
            ["auit_org_name"] = item.AuitOrgName,
            ["is_white"] = item.IsWhite,
            ["white_remark"] = item.WhiteRemark,
            ["file_ids"] = item.FileIds,
            ["brand"] = item.Brand,
            ["plate_color"] = item.PlateColor,
            ["plate_type"] = item.PlateType,
            ["car_color"] = item.CarColor,
            ["data_source"] = item.DataSource,
            ["data_source_name"] = item.DataSourceName,
            ["last_pass_time"] = item.LastPassTime?.ToDateTime(TimeOnly.MinValue),
            ["last_pass_picture"] = item.LastPassPicture,
            ["last_pass_type"] = item.LastPassType,
            ["last_pass_address"] = item.LastPassAddress,
            ["last_pass_longitude"] = item.LastPassLongitude,
            ["last_pass_latitude"] = item.LastPassLatitude,
            ["last_pass_cardirection"] = item.LastPassCardirection,
            ["road_section_id"] = item.RoadSectionId,
            ["section_code"] = item.SectionCode,
            ["road_section_name"] = item.RoadSectionName,
            ["next_pass_time"] = item.NextPassTime?.ToDateTime(TimeOnly.MinValue),
            ["next_pass_type"] = item.NextPassType,
            ["next_pass_address"] = item.NextPassAddress,
            ["next_pass_longitude"] = item.NextPassLongitude,
            ["next_pass_latitude"] = item.NextPassLatitude,
            ["track_id"] = item.TrackId,
            ["track_josn"] = item.TrackJosn,
            ["org_id"] = item.OrgId,
            ["org_code"] = item.OrgCode,
            ["org_name"] = item.OrgName,
            ["gantry_code"] = item.GantryCode,
            ["road_code"] = item.RoadCode,
            ["road_name"] = item.RoadName,
            ["toll_code"] = item.TollCode,
            ["toll_name"] = item.TollName,
            ["link_name"] = item.LinkName,
            ["link_phone"] = item.LinkPhone,
            ["fwqbm"] = item.Fwqbm,
            ["fwqmc"] = item.Fwqmc,
            ["back_col1"] = item.BackCol1,
            ["back_col2"] = item.BackCol2,
            ["remark"] = item.Remark,
            ["status"] = item.Status,
            ["sort"] = item.Sort,
            ["tenant_id"] = item.TenantId
        };

        foreach (var key in values.Where(pair => pair.Value is null).Select(pair => pair.Key).ToArray())
        {
            values.Remove(key);
        }

        return values;
    }

    private static async Task<IReadOnlyList<CarInfo>> ReadRowsAsync(
        DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<CarInfo>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(Map(reader));
        }

        return rows;
    }

    private static CarInfo Map(DbDataReader reader) => new()
    {
        Id = ReadString(reader, "id"),
        CarNo = ReadString(reader, "car_no"),
        CarType = ReadString(reader, "car_type"),
        CarVehicle = ReadString(reader, "car_vehicle"),
        CarNum = ReadInt64(reader, "car_num"),
        EscapedType = ReadString(reader, "escaped_type"),
        EscapedTypeName = ReadString(reader, "escaped_type_name"),
        EscapedAmount = ReadDecimal(reader, "escaped_amount"),
        EscapedNum = ReadInt64(reader, "escaped_num"),
        ReturnAmount = ReadDecimal(reader, "return_amount"),
        TotalAmount = ReadDecimal(reader, "total_amount"),
        ChargeAmount = ReadDecimal(reader, "charge_amount"),
        DifAmount = ReadDecimal(reader, "dif_amount"),
        AuitOrgId = ReadString(reader, "auit_org_id"),
        AuitOrgName = ReadString(reader, "auit_org_name"),
        IsWhite = ReadString(reader, "is_white"),
        WhiteRemark = ReadString(reader, "white_remark"),
        FileIds = ReadString(reader, "file_ids"),
        Brand = ReadString(reader, "brand"),
        PlateColor = ReadString(reader, "plate_color"),
        PlateType = ReadString(reader, "plate_type"),
        CarColor = ReadString(reader, "car_color"),
        DataSource = ReadString(reader, "data_source"),
        DataSourceName = ReadString(reader, "data_source_name"),
        LastPassTime = ReadDateOnly(reader, "last_pass_time"),
        LastPassPicture = ReadString(reader, "last_pass_picture"),
        LastPassType = ReadString(reader, "last_pass_type"),
        LastPassAddress = ReadString(reader, "last_pass_address"),
        LastPassLongitude = ReadString(reader, "last_pass_longitude"),
        LastPassLatitude = ReadString(reader, "last_pass_latitude"),
        LastPassCardirection = ReadString(reader, "last_pass_cardirection"),
        RoadSectionId = ReadString(reader, "road_section_id"),
        SectionCode = ReadString(reader, "section_code"),
        RoadSectionName = ReadString(reader, "road_section_name"),
        NextPassTime = ReadDateOnly(reader, "next_pass_time"),
        NextPassType = ReadString(reader, "next_pass_type"),
        NextPassAddress = ReadString(reader, "next_pass_address"),
        NextPassLongitude = ReadString(reader, "next_pass_longitude"),
        NextPassLatitude = ReadString(reader, "next_pass_latitude"),
        TrackId = ReadString(reader, "track_id"),
        TrackJosn = ReadOptionalString(reader, "track_josn"),
        OrgId = ReadString(reader, "org_id"),
        OrgCode = ReadString(reader, "org_code"),
        OrgName = ReadString(reader, "org_name"),
        GantryCode = ReadString(reader, "gantry_code"),
        RoadCode = ReadString(reader, "road_code"),
        RoadName = ReadString(reader, "road_name"),
        TollCode = ReadString(reader, "toll_code"),
        TollName = ReadString(reader, "toll_name"),
        LinkName = ReadString(reader, "link_name"),
        LinkPhone = ReadString(reader, "link_phone"),
        Fwqbm = ReadString(reader, "fwqbm"),
        Fwqmc = ReadString(reader, "fwqmc"),
        BackCol1 = ReadString(reader, "back_col1"),
        BackCol2 = ReadString(reader, "back_col2"),
        Remark = ReadString(reader, "remark"),
        Status = ReadString(reader, "status"),
        Sort = ReadInt32(reader, "sort"),
        EpsId = ReadInt64(reader, "eps_id"),
        DelFlag = ReadString(reader, "del_flag"),
        CreateBy = ReadInt64(reader, "create_by"),
        CreateTime = ReadDateTime(reader, "create_time"),
        UpdateBy = ReadInt64(reader, "update_by"),
        UpdateTime = ReadDateTime(reader, "update_time"),
        TenantId = ReadInt64(reader, "tenant_id"),
        CreateInfo = ReadOptionalString(reader, "create_info")
    };

    private static string? ReadString(DbDataReader reader, string name) =>
        ReadOptionalString(reader, name) ?? "";

    private static string? ReadOptionalString(DbDataReader reader, string name)
    {
        try
        {
            var ordinal = reader.GetOrdinal(name);
            return reader.IsDBNull(ordinal) ? null : Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
        }
        catch (IndexOutOfRangeException)
        {
            return null;
        }
    }

    private static long? ReadInt64(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt64(reader[name], CultureInfo.InvariantCulture);

    private static int? ReadInt32(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt32(reader[name], CultureInfo.InvariantCulture);

    private static decimal? ReadDecimal(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToDecimal(reader[name], CultureInfo.InvariantCulture);

    private static DateTime? ReadDateTime(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToDateTime(reader[name], CultureInfo.InvariantCulture);

    private static DateOnly? ReadDateOnly(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : DateOnly.FromDateTime(Convert.ToDateTime(reader[name], CultureInfo.InvariantCulture));

    private static DateTime ChinaLocalNow()
    {
        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai");
        }
        catch (TimeZoneNotFoundException)
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        }

        return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime;
    }

    private static void AddParameters(DbCommand command, IReadOnlyDictionary<string, object?> parameters)
    {
        foreach (var (name, value) in parameters)
        {
            AddParameter(command, name, value ?? DBNull.Value);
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
