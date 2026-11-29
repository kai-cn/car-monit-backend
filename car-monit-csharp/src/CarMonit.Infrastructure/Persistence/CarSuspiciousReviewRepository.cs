/*
 * @description 在单一 MySQL 事务中执行 Java cherkCarSuspicious 的状态机和跨表写入。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>可疑车辆核实事务仓储。</summary>
/// <param name="connectionFactory">管理 MySQL 连接工厂。</param>
/// <remarks>
/// 该事务显式锁定 car_suspicious 主行；所有子表与异常流水修改均使用相同 DbConnection/DbTransaction。
/// 车辆列表 Redis 快照刷新不放进数据库事务，必须等 commit 后再执行。
/// </remarks>
public sealed class CarSuspiciousReviewRepository(IDbConnectionFactory connectionFactory)
    : ICarSuspiciousReviewRepository
{
    /// <inheritdoc/>
    public async Task<CarSuspiciousReviewResult> ReviewAsync(
        CarSuspicious request,
        long userId,
        long? epsId,
        long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (userId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(userId), "人工核实必须有有效登录用户。");
        }

        if (string.IsNullOrWhiteSpace(request.Id))
        {
            return Failed("可疑车辆不存在！");
        }

        if (request.IsExcept is not ("0" or "1"))
        {
            return Failed("是否确认逃费字段必须为 0 或 1。");
        }

        var checks = request.CheckList ?? Array.Empty<CarSuspiciousCheck>();
        if (request.IsExcept == "1" && checks.Count == 0)
        {
            return Failed("车辆逃费类型列表不能为空！");
        }

        ValidateReviewInput(request, checks);
        var suspiciousId = request.Id.Trim();

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);

        try
        {
            var original = await LoadLockedCandidateAsync(
                connection, transaction, suspiciousId, cancellationToken).ConfigureAwait(false);
            if (original is null)
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                return Failed("可疑车辆不存在！");
            }

            if (original.Status == "1")
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                return Failed("可疑车辆异常流水已追缴！");
            }

            var carNo = request.CarNo ?? string.Empty;
            var now = ChinaLocalNow();
            var escapedAmount = checks.Sum(item => item.DifAmount ?? 0m);
            var escapedTypes = string.Join(",",
                checks.Select(item => item.EscapedType)
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .SelectMany(value => value!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    .Distinct(StringComparer.Ordinal));

            await ExecuteAsync(
                connection, transaction,
                "DELETE FROM car_suspicious_check WHERE car_id = @carId",
                cancellationToken,
                ("@carId", suspiciousId)).ConfigureAwait(false);

            await ExecuteAsync(
                connection, transaction,
                "DELETE FROM car_except_record WHERE car_id = @carId",
                cancellationToken,
                ("@carId", suspiciousId)).ConfigureAwait(false);

            if (request.IsExcept == "1")
            {
                await EnsureCarInfoAsync(
                    connection, transaction, request, carNo, escapedAmount, escapedTypes,
                    userId, epsId, tenantId, now, cancellationToken).ConfigureAwait(false);

                foreach (var check in checks)
                {
                    await InsertCheckAsync(
                        connection, transaction, check, suspiciousId, carNo,
                        userId, epsId, tenantId, now, cancellationToken).ConfigureAwait(false);

                    await InsertExceptionRecordAsync(
                        connection, transaction, check, original, request,
                        suspiciousId, carNo, userId, epsId, tenantId, now,
                        cancellationToken).ConfigureAwait(false);
                }
            }

            await UpdateSuspiciousAsync(
                connection, transaction, request, suspiciousId, carNo,
                escapedTypes, userId, now, cancellationToken).ConfigureAwait(false);

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new CarSuspiciousReviewResult(
                true, "操作成功！", suspiciousId, escapedAmount, escapedTypes);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private static async Task<OriginalSuspicious?> LoadLockedCandidateAsync(
        DbConnection connection,
        DbTransaction transaction,
        string suspiciousId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT id, status, pass_type, in_station_id, in_station, in_time,
                   gantry_station_id, gantryt_station, gantry_time
            FROM car_suspicious
            WHERE id = @id AND del_flag = '0'
            LIMIT 1
            FOR UPDATE
            """;
        AddParameter(command, "@id", suspiciousId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return new OriginalSuspicious(
            ReadString(reader, "status"),
            ReadString(reader, "pass_type"),
            ReadString(reader, "in_station_id"),
            ReadString(reader, "in_station"),
            ReadDateTime(reader, "in_time"),
            ReadString(reader, "gantry_station_id"),
            ReadString(reader, "gantryt_station"),
            ReadDateTime(reader, "gantry_time"));
    }

    private static async Task EnsureCarInfoAsync(
        DbConnection connection,
        DbTransaction transaction,
        CarSuspicious request,
        string carNo,
        decimal escapedAmount,
        string escapedTypes,
        long userId,
        long? epsId,
        long? tenantId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        await using (var query = connection.CreateCommand())
        {
            query.Transaction = transaction;
            query.CommandText = """
                SELECT id
                FROM car_info
                WHERE car_no = @carNo AND del_flag = '0'
                LIMIT 1
                FOR UPDATE
                """;
            AddParameter(query, "@carNo", carNo);
            var existing = await query.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if (existing is not null && existing is not DBNull)
            {
                return;
            }
        }

        var id = Guid.NewGuid().ToString("N");
        await ExecuteAsync(
            connection,
            transaction,
            """
            INSERT INTO car_info
                (id, del_flag, eps_id, create_by, create_time, update_by, update_time,
                 tenant_id, car_no, car_type, car_num, car_vehicle, plate_color,
                 escaped_type, escaped_amount)
            VALUES
                (@id, '0', @epsId, @createBy, @createTime, @updateBy, @updateTime,
                 @tenantId, @carNo, @carType, @carNum, @carVehicle, @plateColor,
                 @escapedType, @escapedAmount)
            """,
            cancellationToken,
            ("@id", id),
            ("@epsId", epsId),
            ("@createBy", userId),
            ("@createTime", now),
            ("@updateBy", userId),
            ("@updateTime", now),
            ("@tenantId", tenantId),
            ("@carNo", carNo),
            ("@carType", request.CarType),
            ("@carNum", request.CarNum),
            ("@carVehicle", request.CarVehicle),
            ("@plateColor", request.PlateColor),
            ("@escapedType", escapedTypes),
            ("@escapedAmount", escapedAmount)).ConfigureAwait(false);
    }

    private static Task<int> InsertCheckAsync(
        DbConnection connection,
        DbTransaction transaction,
        CarSuspiciousCheck check,
        string suspiciousId,
        string carNo,
        long userId,
        long? epsId,
        long? tenantId,
        DateTime now,
        CancellationToken cancellationToken) =>
        ExecuteAsync(
            connection,
            transaction,
            """
            INSERT INTO car_suspicious_check
                (id, car_id, car_no, suspicous_flag, escaped_type, charge_amount,
                 total_amount, dif_amount, attachments, status, del_flag,
                 eps_id, create_by, create_time, update_by, update_time, tenant_id)
            VALUES
                (@id, @carId, @carNo, @suspicousFlag, @escapedType, @chargeAmount,
                 @totalAmount, @difAmount, @attachments, '0', '0',
                 @epsId, @createBy, @createTime, @updateBy, @updateTime, @tenantId)
            """,
            cancellationToken,
            ("@id", Guid.NewGuid().ToString("N")),
            ("@carId", suspiciousId),
            ("@carNo", carNo),
            ("@suspicousFlag", check.SuspicousFlag ?? "1"),
            ("@escapedType", check.EscapedType),
            ("@chargeAmount", check.ChargeAmount),
            ("@totalAmount", check.TotalAmount),
            ("@difAmount", check.DifAmount),
            ("@attachments", check.Attachments),
            ("@epsId", epsId),
            ("@createBy", userId),
            ("@createTime", now),
            ("@updateBy", userId),
            ("@updateTime", now),
            ("@tenantId", tenantId));

    private static Task<int> InsertExceptionRecordAsync(
        DbConnection connection,
        DbTransaction transaction,
        CarSuspiciousCheck check,
        OriginalSuspicious original,
        CarSuspicious request,
        string suspiciousId,
        string carNo,
        long userId,
        long? epsId,
        long? tenantId,
        DateTime now,
        CancellationToken cancellationToken) =>
        ExecuteAsync(
            connection,
            transaction,
            """
            INSERT INTO car_except_record
                (id, car_id, car_no, car_type, car_vehicle, car_num, pass_type,
                 in_station_id, in_station, in_time, out_station_id, out_station,
                 out_time, total_amount, charge_amount, dif_amount, escaped_type,
                 status, sort, eps_id, del_flag, create_by, create_time,
                 update_by, update_time, tenant_id)
            VALUES
                (@id, @carId, @carNo, @carType, @carVehicle, @carNum, @passType,
                 @inStationId, @inStation, @inTime, @outStationId, @outStation,
                 @outTime, @totalAmount, @chargeAmount, @difAmount, @escapedType,
                 '0', 0, @epsId, '0', @createBy, @createTime,
                 @updateBy, @updateTime, @tenantId)
            """,
            cancellationToken,
            ("@id", Guid.NewGuid().ToString("N")),
            ("@carId", suspiciousId),
            ("@carNo", carNo),
            ("@carType", request.CarType),
            ("@carVehicle", request.CarVehicle),
            ("@carNum", request.CarNum),
            ("@passType", original.PassType),
            ("@inStationId", original.InStationId),
            ("@inStation", original.InStation),
            ("@inTime", original.InTime),
            // NOTE: Java maps the abnormal gantry as the exception record's out station; preserve that behavior.
            ("@outStationId", original.GantryStationId),
            ("@outStation", original.GantryStationName),
            ("@outTime", original.GantryTime),
            ("@totalAmount", check.TotalAmount),
            ("@chargeAmount", check.ChargeAmount),
            ("@difAmount", check.DifAmount),
            ("@escapedType", check.EscapedType),
            ("@epsId", epsId),
            ("@createBy", userId),
            ("@createTime", now),
            ("@updateBy", userId),
            ("@updateTime", now),
            ("@tenantId", tenantId));

    private static Task<int> UpdateSuspiciousAsync(
        DbConnection connection,
        DbTransaction transaction,
        CarSuspicious request,
        string suspiciousId,
        string carNo,
        string escapedTypes,
        long userId,
        DateTime now,
        CancellationToken cancellationToken) =>
        ExecuteAsync(
            connection,
            transaction,
            """
            UPDATE car_suspicious
            SET check_status = '1',
                is_except = @isExcept,
                except_remark = @exceptRemark,
                except_file_ids = @exceptFileIds,
                pass_type = @passType,
                plate_color = @plateColor,
                car_no = @carNo,
                car_type = @carType,
                car_vehicle = @carVehicle,
                car_num = @carNum,
                escaped_type = @escapedType,
                remark = @remark,
                update_by = @updateBy,
                update_time = @updateTime
            WHERE id = @id AND del_flag = '0'
            """,
            cancellationToken,
            ("@isExcept", request.IsExcept),
            ("@exceptRemark", request.ExceptRemark),
            ("@exceptFileIds", request.IsExcept == "0" ? "" : request.ExceptFileIds),
            ("@passType", request.PassType),
            ("@plateColor", request.PlateColor),
            ("@carNo", carNo),
            ("@carType", request.CarType),
            ("@carVehicle", request.CarVehicle),
            ("@carNum", request.CarNum),
            ("@escapedType", request.IsExcept == "0" ? "" : escapedTypes),
            ("@remark", request.Remark),
            ("@updateBy", userId),
            ("@updateTime", now),
            ("@id", suspiciousId));

    private static void ValidateReviewInput(CarSuspicious request, IReadOnlyList<CarSuspiciousCheck> checks)
    {
        ValidateLength(request.CarNo, 100, nameof(request.CarNo));
        ValidateLength(request.CarType, 50, nameof(request.CarType));
        ValidateLength(request.CarVehicle, 50, nameof(request.CarVehicle));
        ValidateLength(request.PlateColor, 10, nameof(request.PlateColor));
        ValidateLength(request.PassType, 100, nameof(request.PassType));
        ValidateLength(request.ExceptRemark, 500, nameof(request.ExceptRemark));
        ValidateLength(request.ExceptFileIds, 500, nameof(request.ExceptFileIds));
        foreach (var item in checks)
        {
            ValidateMoney(item.ChargeAmount, nameof(item.ChargeAmount));
            ValidateMoney(item.TotalAmount, nameof(item.TotalAmount));
            ValidateMoney(item.DifAmount, nameof(item.DifAmount));
            ValidateLength(item.EscapedType, 50, nameof(item.EscapedType));
        }
    }

    private static void ValidateMoney(decimal? amount, string name)
    {
        if (amount.HasValue &&
            (decimal.Round(amount.Value, 2) != amount.Value ||
             decimal.Abs(amount.Value) >= 100_000_000_000_000_000m))
        {
            throw new ArgumentOutOfRangeException(name, "金额必须符合 decimal(19,2) 精度和范围。");
        }
    }

    private static void ValidateLength(string? value, int maximum, string name)
    {
        if (value is not null && value.Length > maximum)
        {
            throw new ArgumentOutOfRangeException(name, $"字段长度不能超过 {maximum} 个字符。");
        }
    }

    private static async Task<int> ExecuteAsync(
        DbConnection connection,
        DbTransaction transaction,
        string sql,
        CancellationToken cancellationToken,
        params (string Name, object? Value)[] values)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in values)
        {
            AddParameter(command, name, value ?? DBNull.Value);
        }

        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string? ReadString(System.Data.Common.DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToString(reader[name], CultureInfo.InvariantCulture);

    private static DateTime? ReadDateTime(System.Data.Common.DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToDateTime(reader[name], CultureInfo.InvariantCulture);

    private static void AddParameter(System.Data.Common.DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static DateTime ChinaLocalNow()
    {
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"); }
        return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime;
    }

    private sealed record OriginalSuspicious(
        string? Status,
        string? PassType,
        string? InStationId,
        string? InStation,
        DateTime? InTime,
        string? GantryStationId,
        string? GantryStationName,
        DateTime? GantryTime);

    private static CarSuspiciousReviewResult Failed(string message) =>
        new(false, message, null, 0m, "");
}
