/*
 * @description 访问 sys_logininfor 与 sys_oper_log，保持 Java Mapper 过滤和降序排序。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Monitoring;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>两个系统监控日志表的 MySQL ADO.NET 仓储。</summary>
/// <param name="connectionFactory">后台业务数据库连接工厂。</param>
public sealed class SysMonitorLogRepository(IDbConnectionFactory connectionFactory) : ISysMonitorLogRepository
{
    private const string LoginColumns =
        "info_id, user_name, ipaddr, login_location, browser, os, status, msg, login_time";
    private const string OperColumns =
        "oper_id, title, business_type, method, request_method, operator_type, oper_name, dept_name, " +
        "oper_url, oper_ip, oper_location, oper_param, json_result, status, error_msg, oper_time";

    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysLogininfor> Rows, long Total)> QueryLogininforAsync(
        SysLogininforQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        QueryPageAsync(LoginColumns, "sys_logininfor", "info_id", SysMonitorLogSqlBuilder.BuildLogin(query),
            pageNum, pageSize, MapLoginAsync, cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysOperLog> Rows, long Total)> QueryOperLogAsync(
        SysOperLogQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        QueryPageAsync(OperColumns, "sys_oper_log", "oper_id", SysMonitorLogSqlBuilder.BuildOper(query),
            pageNum, pageSize, MapOperAsync, cancellationToken);

    /// <inheritdoc/>
    public Task<int> DeleteLogininforAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken = default) =>
        DeleteByIdsAsync("sys_logininfor", "info_id", ids, cancellationToken);

    /// <inheritdoc/>
    public Task<int> DeleteOperLogAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken = default) =>
        DeleteByIdsAsync("sys_oper_log", "oper_id", ids, cancellationToken);

    /// <inheritdoc/>
    public Task CleanLogininforAsync(CancellationToken cancellationToken = default) =>
        ExecuteAsync("TRUNCATE TABLE sys_logininfor", cancellationToken);

    /// <inheritdoc/>
    public Task CleanOperLogAsync(CancellationToken cancellationToken = default) =>
        ExecuteAsync("TRUNCATE TABLE sys_oper_log", cancellationToken);

    private async Task<(IReadOnlyList<T> Rows, long Total)> QueryPageAsync<T>(
        string columns,
        string table,
        string orderColumn,
        SysMonitorLogSqlBuilder.SqlParts parts,
        int pageNum,
        int pageSize,
        Func<DbDataReader, T> mapper,
        CancellationToken cancellationToken)
    {
        var size = Math.Clamp(pageSize, 1, 10_000);
        var page = Math.Max(1, pageNum);
        var offset = checked((long)(page - 1) * size);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(1) FROM " + table + " " + parts.WhereSql;
        AddParameters(countCommand, parts.Parameters);
        var total = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
            CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + columns + " FROM " + table + " " + parts.WhereSql +
            " ORDER BY " + orderColumn + " DESC LIMIT @pageSize OFFSET @offset";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@pageSize", size);
        AddParameter(command, "@offset", offset);

        var rows = new List<T>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            rows.Add(mapper(reader));
        return (rows, total);
    }

    private async Task<int> DeleteByIdsAsync(
        string table, string idColumn, IReadOnlyList<long> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0) return 0;
        if (ids.Count > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多处理 500 条日志记录。");
        var names = new List<string>();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        for (var index = 0; index < ids.Count; index++)
        {
            var name = "@id" + index;
            names.Add(name);
            AddParameter(command, name, ids[index]);
        }
        command.CommandText = "DELETE FROM " + table + " WHERE " + idColumn +
            " IN (" + string.Join(", ", names) + ")";
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task ExecuteAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static SysLogininfor MapLoginAsync(DbDataReader reader) => new()
    {
        InfoId = ReadLong(reader, "info_id"),
        UserName = ReadString(reader, "user_name"),
        Ipaddr = ReadString(reader, "ipaddr"),
        LoginLocation = ReadString(reader, "login_location"),
        Browser = ReadString(reader, "browser"),
        Os = ReadString(reader, "os"),
        Status = ReadString(reader, "status"),
        Msg = ReadString(reader, "msg"),
        LoginTime = ReadDateTime(reader, "login_time")
    };

    private static SysOperLog MapOperAsync(DbDataReader reader) => new()
    {
        OperId = ReadLong(reader, "oper_id"),
        Title = ReadString(reader, "title"),
        BusinessType = ReadNullableInt(reader, "business_type"),
        Method = ReadString(reader, "method"),
        RequestMethod = ReadString(reader, "request_method"),
        OperatorType = ReadNullableInt(reader, "operator_type"),
        OperName = ReadString(reader, "oper_name"),
        DeptName = ReadString(reader, "dept_name"),
        OperUrl = ReadString(reader, "oper_url"),
        OperIp = ReadString(reader, "oper_ip"),
        OperLocation = ReadString(reader, "oper_location"),
        OperParam = ReadString(reader, "oper_param"),
        JsonResult = ReadString(reader, "json_result"),
        Status = ReadNullableInt(reader, "status"),
        ErrorMsg = ReadString(reader, "error_msg"),
        OperTime = ReadDateTime(reader, "oper_time")
    };

    private static string? ReadString(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToString(reader[name], CultureInfo.InvariantCulture);

    private static long ReadLong(DbDataReader reader, string name) =>
        Convert.ToInt64(reader[name], CultureInfo.InvariantCulture);

    private static int? ReadNullableInt(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToInt32(reader[name], CultureInfo.InvariantCulture);

    private static DateTime? ReadDateTime(DbDataReader reader, string name) =>
        reader[name] is DBNull ? null : Convert.ToDateTime(reader[name], CultureInfo.InvariantCulture);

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
