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
                INSERT INTO car_suspicious_back
                SELECT *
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
