/*
 * @description 实现异常流水机构分页与时间区间冲突保护的事务写入。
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

/// <summary>异常流水仓储的分页/写入扩展实现。</summary>
public sealed partial class CarExceptRecordRepository
{
    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryOrganizationPageAsync(
        CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!query.OrgId.HasValue)
        {
            throw new ArgumentException("单位模式查询必须提供管理中心 OrgId。", nameof(query));
        }

        var parts = CarExceptRecordSqlBuilder.Build(query);
        var size = Math.Clamp(pageSize, 1, 200);
        var page = Math.Max(1, pageNum);
        var offset = checked((long)(page - 1) * size);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(1) " + parts.FromSql + " " + parts.WhereSql;
        AddParameters(countCommand, parts.Parameters);
        var total = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
            CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + " " + parts.FromSql + " " + parts.WhereSql +
            " ORDER BY t.dif_amount DESC, t.create_time DESC, t.id LIMIT @pageSize OFFSET @offset";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@pageSize", size);
        AddParameter(command, "@offset", offset);
        return (await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false), total);
    }

    /// <inheritdoc/>
    public async Task<CarExceptRecordSaveResult> SaveAsync(
        CarExceptRecord item, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(userId), "异常流水写入必须携带有效登录用户。");
        }

        var carNo = item.CarNo?.Trim();
        if (string.IsNullOrWhiteSpace(carNo))
        {
            throw new ArgumentException("异常流水车牌号不能为空。", nameof(item));
        }

        if (item.InTime.HasValue && item.OutTime.HasValue && item.InTime.Value > item.OutTime.Value)
        {
            throw new ArgumentException("入口时间不能晚于出口时间。", nameof(item));
        }

        ValidateMoney(item.TotalAmount, nameof(item.TotalAmount));
        ValidateMoney(item.ChargeAmount, nameof(item.ChargeAmount));
        ValidateMoney(item.DifAmount, nameof(item.DifAmount));
        if (item.TotalAmount.HasValue && item.ChargeAmount.HasValue)
        {
            item.DifAmount = item.TotalAmount.Value - item.ChargeAmount.Value;
            ValidateMoney(item.DifAmount, nameof(item.DifAmount));
        }

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);

        try
        {
            var updating = !string.IsNullOrWhiteSpace(item.Id);
            string? oldCarNo = null;
            if (updating)
            {
                await using var lockCommand = connection.CreateCommand();
                lockCommand.Transaction = transaction;
                lockCommand.CommandText = "SELECT car_no FROM car_except_record WHERE id = @id AND del_flag = '0' LIMIT 1 FOR UPDATE";
                AddParameter(lockCommand, "@id", item.Id!);
                var found = await lockCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if (found is null or DBNull)
                {
                    await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    return new CarExceptRecordSaveResult(CarExceptRecordSaveStatus.NotFound, item.Id!);
                }

                oldCarNo = Convert.ToString(found, CultureInfo.InvariantCulture);
            }

            if (item.InTime.HasValue && item.OutTime.HasValue)
            {
                await using var overlapCommand = connection.CreateCommand();
                overlapCommand.Transaction = transaction;
                overlapCommand.CommandText = "SELECT id FROM car_except_record " +
                    "WHERE del_flag = '0' AND car_no = @carNo " +
                    "AND out_time >= @inTime AND in_time <= @outTime " +
                    "AND (@excludeId IS NULL OR id <> @excludeId) LIMIT 1 FOR UPDATE";
                AddParameter(overlapCommand, "@carNo", carNo);
                AddParameter(overlapCommand, "@inTime", item.InTime.Value);
                AddParameter(overlapCommand, "@outTime", item.OutTime.Value);
                AddParameter(overlapCommand, "@excludeId", updating ? item.Id! : DBNull.Value);
                var overlap = await overlapCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if (overlap is not null and not DBNull)
                {
                    await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    return new CarExceptRecordSaveResult(
                        CarExceptRecordSaveStatus.TimeOverlap, updating ? item.Id! : string.Empty);
                }
            }

            var now = GetChinaLocalNow();
            if (updating)
            {
                var values = BuildWriteValues(item);
                values["update_by"] = userId;
                values["update_time"] = now;
                var assignments = values.Keys.Select(column => column + " = @" + column).ToArray();
                await using var updateCommand = connection.CreateCommand();
                updateCommand.Transaction = transaction;
                updateCommand.CommandText = "UPDATE car_except_record SET " + string.Join(", ", assignments) +
                    " WHERE id = @id AND del_flag = '0'";
                AddParameters(updateCommand, values);
                AddParameter(updateCommand, "@id", item.Id!);
                var count = await updateCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                if (count == 0)
                {
                    await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    return new CarExceptRecordSaveResult(CarExceptRecordSaveStatus.NotFound, item.Id!);
                }
            }
            else
            {
                item.Id = Guid.NewGuid().ToString("N");
                item.Status ??= "0";
                item.DelFlag = "0";
                item.CreateBy = userId;
                item.CreateTime = now;
                item.UpdateBy = userId;
                item.UpdateTime = now;
                item.EpsId = epsId;
                item.TenantId = tenantId;
                var values = BuildWriteValues(item);
                values["id"] = item.Id;
                values["del_flag"] = "0";
                values["create_by"] = userId;
                values["create_time"] = now;
                values["update_by"] = userId;
                values["update_time"] = now;
                values["eps_id"] = epsId;
                values["tenant_id"] = tenantId;
                var columns = values.Keys.ToArray();
                await using var insertCommand = connection.CreateCommand();
                insertCommand.Transaction = transaction;
                insertCommand.CommandText = "INSERT INTO car_except_record (" +
                    string.Join(", ", columns) + ") VALUES (" +
                    string.Join(", ", columns.Select(column => "@" + column)) + ")";
                AddParameters(insertCommand, values);
                await insertCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            if (!string.IsNullOrWhiteSpace(oldCarNo) && !string.Equals(oldCarNo, carNo, StringComparison.Ordinal))
            {
                await RefreshVehicleSummaryAsync(connection, transaction, oldCarNo, cancellationToken).ConfigureAwait(false);
            }

            await RefreshVehicleSummaryAsync(connection, transaction, carNo, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new CarExceptRecordSaveResult(CarExceptRecordSaveStatus.Saved, item.Id!);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<CarExceptRecord?> CountByPlateAsync(
        string carNo, string? status = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(carNo))
        {
            throw new ArgumentException("车牌号不能为空。", nameof(carNo));
        }

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT car_no, COUNT(1) AS except_num, " +
            "ROUND(COALESCE(SUM(dif_amount), 0), 2) AS except_amount, " +
            "ROUND(COALESCE(SUM(total_amount), 0), 2) AS total_amount, " +
            "ROUND(COALESCE(SUM(charge_amount), 0), 2) AS charge_amount " +
            "FROM car_except_record WHERE del_flag = '0' AND car_no = @carNo" +
            (string.IsNullOrWhiteSpace(status) ? "" : " AND status = @status") +
            " GROUP BY car_no";
        AddParameter(command, "@carNo", carNo.Trim());
        if (!string.IsNullOrWhiteSpace(status)) AddParameter(command, "@status", status.Trim());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) return null;
        return new CarExceptRecord
        {
            CarNo = ReadString(reader, "car_no"),
            ExceptNum = Convert.ToInt32(reader["except_num"], CultureInfo.InvariantCulture),
            ExceptAmount = Convert.ToDecimal(reader["except_amount"], CultureInfo.InvariantCulture),
            TotalAmount = Convert.ToDecimal(reader["total_amount"], CultureInfo.InvariantCulture),
            ChargeAmount = Convert.ToDecimal(reader["charge_amount"], CultureInfo.InvariantCulture)
        };
    }

    /// <inheritdoc/>
    public async Task<string> GetConfirmIdAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT id FROM car_confim_free WHERE del_flag = '0' " +
            "AND FIND_IN_SET(@exceptId, except_ids) > 0 ORDER BY create_time DESC, id LIMIT 1";
        AddParameter(command, "@exceptId", id.Trim());
        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return value is null or DBNull ? "-1" : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "-1";
    }

    /// <inheritdoc/>
    public async Task<CarExceptRecordDeleteResult> DeleteAsync(
        IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var values = NormalizeRecordIds(ids, 200);
        if (values.Length == 0) return new CarExceptRecordDeleteResult(CarExceptRecordDeleteStatus.Deleted, 0);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        try
        {
            await using var lockCommand = connection.CreateCommand();
            lockCommand.Transaction = transaction;
            var lockNames = AddRecordIdParameters(lockCommand, values, "@lockId");
            lockCommand.CommandText = "SELECT id FROM car_except_record WHERE del_flag = '0' AND id IN (" +
                string.Join(", ", lockNames) + ") ORDER BY id FOR UPDATE";
            var lockedIds = new List<string>();
            await using (var reader = await lockCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    lockedIds.Add(Convert.ToString(reader["id"], CultureInfo.InvariantCulture) ?? "");
            }
            if (lockedIds.Count == 0)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new CarExceptRecordDeleteResult(CarExceptRecordDeleteStatus.NotFound, 0);
            }

            await using var relationCommand = connection.CreateCommand();
            relationCommand.Transaction = transaction;
            var relationTerms = AddRecordIdParameters(relationCommand, lockedIds, "@confirmId");
            relationCommand.CommandText = "SELECT id FROM car_confim_free WHERE del_flag = '0' AND (" +
                string.Join(" OR ", relationTerms.Select(name => "FIND_IN_SET(" + name + ", except_ids) > 0")) +
                ") LIMIT 1 FOR UPDATE";
            var linked = await relationCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if (linked is not null and not DBNull)
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                return new CarExceptRecordDeleteResult(CarExceptRecordDeleteStatus.BlockedByConfirmation, 0);
            }

            await using var deleteCommand = connection.CreateCommand();
            deleteCommand.Transaction = transaction;
            var deleteNames = AddRecordIdParameters(deleteCommand, lockedIds, "@deleteId");
            deleteCommand.CommandText = "UPDATE car_except_record SET del_flag = '1', update_time = @updateTime " +
                "WHERE del_flag = '0' AND id IN (" + string.Join(", ", deleteNames) + ")";
            AddParameter(deleteCommand, "@updateTime", GetChinaLocalNow());
            var affected = await deleteCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return affected == 0
                ? new CarExceptRecordDeleteResult(CarExceptRecordDeleteStatus.NotFound, 0)
                : new CarExceptRecordDeleteResult(CarExceptRecordDeleteStatus.Deleted, affected);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<int> DeleteByCarIdAsync(string carId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(carId)) throw new ArgumentException("车辆 ID 不能为空。", nameof(carId));
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        try
        {
            await using var lockCommand = connection.CreateCommand();
            lockCommand.Transaction = transaction;
            lockCommand.CommandText = "SELECT id FROM car_except_record WHERE car_id = @carId ORDER BY id FOR UPDATE";
            AddParameter(lockCommand, "@carId", carId.Trim());
            var ids = new List<string>();
            await using (var reader = await lockCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    ids.Add(Convert.ToString(reader["id"], CultureInfo.InvariantCulture) ?? "");
            }
            if (ids.Count == 0)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return 0;
            }
            await using var relationCommand = connection.CreateCommand();
            relationCommand.Transaction = transaction;
            var terms = AddRecordIdParameters(relationCommand, ids, "@carExceptId");
            relationCommand.CommandText = "SELECT id FROM car_confim_free WHERE del_flag = '0' AND (" +
                string.Join(" OR ", terms.Select(name => "FIND_IN_SET(" + name + ", except_ids) > 0")) +
                ") LIMIT 1 FOR UPDATE";
            if (await relationCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is not null and not DBNull)
                throw new InvalidOperationException("车辆异常流水已补缴，不能物理删除。");

            await using var deleteCommand = connection.CreateCommand();
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = "DELETE FROM car_except_record WHERE car_id = @carId";
            AddParameter(deleteCommand, "@carId", carId.Trim());
            var affected = await deleteCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await RefreshVehicleSummaryAsync(connection, transaction, carId.Trim(), cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return affected;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<int> UpdateStatusAsync(
        IReadOnlyList<string> ids, string status, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (string.IsNullOrWhiteSpace(status)) throw new ArgumentException("补缴状态不能为空。", nameof(status));
        var values = NormalizeRecordIds(ids, 500);
        if (values.Length == 0) return 0;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var names = AddRecordIdParameters(command, values, "@statusId");
        command.CommandText = "UPDATE car_except_record SET status = @status " +
            "WHERE del_flag = '0' AND id IN (" + string.Join(", ", names) + ")";
        AddParameter(command, "@status", status.Trim());
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string[] NormalizeRecordIds(IReadOnlyList<string> ids, int maxCount)
    {
        var values = ids.Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (values.Length > maxCount)
            throw new ArgumentOutOfRangeException(nameof(ids), "单次操作记录 ID 数量超过允许上限。");
        if (values.Any(value => value.Length > 50))
            throw new ArgumentException("异常流水 ID 不能超过 50 个字符。", nameof(ids));
        return values;
    }

    private static IReadOnlyList<string> AddRecordIdParameters(DbCommand command, IReadOnlyList<string> ids, string prefix)
    {
        var names = new List<string>(ids.Count);
        for (var index = 0; index < ids.Count; index++)
        {
            var name = prefix + index.ToString(CultureInfo.InvariantCulture);
            names.Add(name);
            AddParameter(command, name, ids[index]);
        }
        return names;
    }

    private static async Task RefreshVehicleSummaryAsync(
        DbConnection connection, DbTransaction transaction, string carNo, CancellationToken cancellationToken)
    {
        await using var aggregateCommand = connection.CreateCommand();
        aggregateCommand.Transaction = transaction;
        aggregateCommand.CommandText = "SELECT GROUP_CONCAT(DISTINCT escaped_type ORDER BY escaped_type SEPARATOR ',') AS escaped_type, " +
            "ROUND(COALESCE(SUM(COALESCE(dif_amount, 0)), 0), 2) AS escaped_amount " +
            "FROM car_except_record WHERE del_flag = '0' AND car_no = @carNo";
        AddParameter(aggregateCommand, "@carNo", carNo);
        string? escapedTypes = null;
        decimal escapedAmount = 0m;
        await using (var reader = await aggregateCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                escapedTypes = reader["escaped_type"] is DBNull ? null : Convert.ToString(reader["escaped_type"], CultureInfo.InvariantCulture);
                escapedAmount = reader["escaped_amount"] is DBNull ? 0m : Convert.ToDecimal(reader["escaped_amount"], CultureInfo.InvariantCulture);
            }
        }

        await using var updateCommand = connection.CreateCommand();
        updateCommand.Transaction = transaction;
        updateCommand.CommandText = "UPDATE car_info SET escaped_type = @escapedType, escaped_amount = @escapedAmount " +
            "WHERE car_no = @carNo AND del_flag = '0'";
        AddParameter(updateCommand, "@escapedType", (object?)escapedTypes ?? DBNull.Value);
        AddParameter(updateCommand, "@escapedAmount", escapedAmount);
        AddParameter(updateCommand, "@carNo", carNo);
        await updateCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string, object?> BuildWriteValues(CarExceptRecord item)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["car_id"] = item.CarId, ["car_no"] = item.CarNo, ["car_type"] = item.CarType,
            ["car_vehicle"] = item.CarVehicle, ["car_num"] = item.CarNum, ["pass_type"] = item.PassType,
            ["in_station_id"] = item.InStationId, ["in_station"] = item.InStation, ["in_time"] = item.InTime,
            ["out_station_id"] = item.OutStationId, ["out_station"] = item.OutStation, ["out_time"] = item.OutTime,
            ["total_amount"] = item.TotalAmount, ["charge_amount"] = item.ChargeAmount, ["dif_amount"] = item.DifAmount,
            ["escaped_type"] = item.EscapedType, ["confirm_id"] = item.ConfirmId, ["remark"] = item.Remark,
            ["back_col1"] = item.BackCol1, ["back_col2"] = item.BackCol2, ["status"] = item.Status,
            ["sort"] = item.Sort, ["eps_id"] = item.EpsId, ["del_flag"] = item.DelFlag,
            ["create_by"] = item.CreateBy, ["create_time"] = item.CreateTime, ["update_by"] = item.UpdateBy,
            ["update_time"] = item.UpdateTime, ["tenant_id"] = item.TenantId
        };
        return values.Where(pair => pair.Value is not null)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    }

    private static void ValidateMoney(decimal? value, string name)
    {
        if (value is null) return;
        if (decimal.Round(value.Value, 2) != value.Value || decimal.Abs(value.Value) >= 100_000_000_000_000_000m)
        {
            throw new ArgumentOutOfRangeException(name, "金额必须符合数据库 decimal(19,2) 精度和范围。");
        }
    }

    private static DateTime GetChinaLocalNow()
    {
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"); }
        return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime;
    }
}