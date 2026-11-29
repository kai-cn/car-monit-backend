/*
 * @description 通过单一 MySQL 事务将到期可疑车辆有效记录复制到历史表并清理当前表。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Data;
using CarMonit.Application.Abstractions;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>可疑车辆当前/历史表归档仓储。</summary>
/// <param name="connectionFactory">后台管理 MySQL 连接工厂。</param>
public sealed class CarSuspiciousArchiveRepository(
    IDbConnectionFactory connectionFactory) : ICarSuspiciousArchiveRepository
{
    /// <inheritdoc/>
    public async Task<CarSuspiciousArchiveRepositoryResult> ArchiveBeforeAsync(
        DateTime cutoffLocal,
        CancellationToken cancellationToken = default)
    {
        if (cutoffLocal.Kind == DateTimeKind.Utc)
        {
            throw new ArgumentException("归档截止时间必须为 Asia/Shanghai 本地时间，不能传 UTC DateTime。", nameof(cutoffLocal));
        }

        var cutoff = DateTime.SpecifyKind(cutoffLocal, DateTimeKind.Unspecified);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);

        try
        {
            await using var archiveCommand = connection.CreateCommand();
            archiveCommand.Transaction = transaction;
            archiveCommand.CommandText = """
                INSERT INTO car_suspicious_back (id, plate_color, car_no, car_type, car_vehicle, car_num, pass_type, in_station_id, in_station, in_time, out_station_id, out_station, out_time, gantry_station_id, gantryt_station, gantry_time, file_ids, out_gantry_station_id, out_gantryt_station, out_gantry_time, out_file_ids, escaped_type, escaped_type_name, escaped_num, is_except, except_remark, except_file_ids, check_status, org_id, org_name, is_white, white_remark, white_file_ids, road_code, road_name, section_code, section_name, track_id, track_josn, track_names, back_col1, back_col2, status, remark, sort, eps_id, del_flag, create_by, create_time, update_by, update_time, tenant_id)
                SELECT id, plate_color, car_no, car_type, car_vehicle, car_num, pass_type, in_station_id, in_station, in_time, out_station_id, out_station, out_time, gantry_station_id, gantryt_station, gantry_time, file_ids, out_gantry_station_id, out_gantryt_station, out_gantry_time, out_file_ids, escaped_type, escaped_type_name, escaped_num, is_except, except_remark, except_file_ids, check_status, org_id, org_name, is_white, white_remark, white_file_ids, road_code, road_name, section_code, section_name, track_id, track_josn, track_names, back_col1, back_col2, status, remark, sort, eps_id, del_flag, create_by, create_time, update_by, update_time, tenant_id
                FROM car_suspicious
                WHERE del_flag = '0'
                  AND in_time <= @cutoff
                """;
            AddParameter(archiveCommand, "@cutoff", cutoff);
            var archived = await archiveCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

            await using var deleteCommand = connection.CreateCommand();
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = """
                DELETE FROM car_suspicious
                WHERE in_time <= @cutoff
                """;
            AddParameter(deleteCommand, "@cutoff", cutoff);
            var deleted = await deleteCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new CarSuspiciousArchiveRepositoryResult(archived, deleted);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private static void AddParameter(
        System.Data.Common.DbCommand command,
        string name,
        object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
