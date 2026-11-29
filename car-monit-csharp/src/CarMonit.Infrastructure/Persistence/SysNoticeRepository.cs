/*
 * @description 使用参数化 ADO.NET SQL 迁移 Java SysNoticeMapper 的公告查询与写入。
 * @author GPT-6
 * @date 2026-11-29 22:30:00
 * @dependencies System.Data.Common、MySqlConnector
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>后台 MySQL sys_notice 仓储；内容字段按 Java Mapper CAST 成字符串返回。</summary>
public sealed class SysNoticeRepository(IDbConnectionFactory connectionFactory) : ISysNoticeRepository
{
    private const string Columns = """
        t.notice_id, t.notice_title, t.notice_type, CAST(t.notice_content AS CHAR) AS notice_content,
        t.status, t.create_by, t.create_time, t.update_by, t.update_time, t.remark,
        t.buss_id, t.buss_name, t.tenant_id
        """;

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<SysNotice> Rows, long Total)> QueryAsync(
        SysNoticeQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = SysNoticeSqlBuilder.BuildWhere(query);
        var offset = checked((long)(Math.Max(1, pageNum) - 1) * Math.Clamp(pageSize, 1, 200));
        var safePageSize = Math.Clamp(pageSize, 1, 200);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        long total;
        await using (var count = connection.CreateCommand())
        {
            count.CommandText = "SELECT COUNT(1) FROM sys_notice t" + parts.WhereClause;
            AddParameters(count, parts.Parameters);
            total = Convert.ToInt64(await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
                CultureInfo.InvariantCulture);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_notice t{parts.WhereClause} ORDER BY t.create_time DESC LIMIT @offset, @pageSize";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@offset", offset);
        AddParameter(command, "@pageSize", safePageSize);
        return (await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false), total);
    }

    /// <inheritdoc/>
    public async Task<SysNotice?> FindByIdAsync(long noticeId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_notice t WHERE t.notice_id=@noticeId";
        AddParameter(command, "@noticeId", noticeId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public async Task<long> InsertAsync(SysNotice notice, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notice);
        var columns = new List<string>();
        var values = new List<string>();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        AddOptionalInsert(command, columns, values, "notice_title", "@noticeTitle", notice.NoticeTitle);
        AddOptionalInsert(command, columns, values, "notice_type", "@noticeType", notice.NoticeType);
        AddOptionalInsert(command, columns, values, "notice_content", "@noticeContent", notice.NoticeContent);
        AddOptionalInsert(command, columns, values, "status", "@status", notice.Status);
        AddOptionalInsert(command, columns, values, "remark", "@remark", notice.Remark);
        AddOptionalInsert(command, columns, values, "create_by", "@createBy", notice.CreateBy);
        AddInsertIfNotNull(command, columns, values, "buss_id", "@bussId", notice.BussId);
        AddInsertIfNotNull(command, columns, values, "buss_name", "@bussName", notice.BussName);
        if (notice.TenantId.HasValue) AddInsertIfNotNull(command, columns, values, "tenant_id", "@tenantId", notice.TenantId.Value);
        columns.Add("create_time");
        values.Add("sysdate()");
        command.CommandText = $"INSERT INTO sys_notice({string.Join(", ", columns)}) VALUES({string.Join(", ", values)})";
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        command.Parameters.Clear();
        command.CommandText = "SELECT LAST_INSERT_ID()";
        var id = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(id ?? 0L, CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysNotice notice, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notice);
        if (notice.NoticeId is not > 0) throw new ArgumentException("修改公告必须提供 noticeId。", nameof(notice));
        var sets = new List<string>();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        AddUpdate(command, sets, "notice_title", "@noticeTitle", notice.NoticeTitle, skipEmpty: true);
        AddUpdate(command, sets, "notice_type", "@noticeType", notice.NoticeType, skipEmpty: true);
        AddUpdate(command, sets, "notice_content", "@noticeContent", notice.NoticeContent);
        AddUpdate(command, sets, "status", "@status", notice.Status, skipEmpty: true);
        AddUpdate(command, sets, "update_by", "@updateBy", notice.UpdateBy, skipEmpty: true);
        AddUpdate(command, sets, "buss_id", "@bussId", notice.BussId, skipEmpty: true);
        AddUpdate(command, sets, "buss_name", "@bussName", notice.BussName, skipEmpty: true);
        sets.Add("update_time = sysdate()");
        AddParameter(command, "@noticeId", notice.NoticeId.Value);
        command.CommandText = $"UPDATE sys_notice SET {string.Join(", ", sets)} WHERE notice_id=@noticeId";
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<long> noticeIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(noticeIds);
        var ids = noticeIds.Where(id => id > 0).Distinct().ToArray();
        if (ids.Length == 0) return 0;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        var parameters = ids.Select((_, i) => $"@noticeId{i}").ToArray();
        command.CommandText = $"DELETE FROM sys_notice WHERE notice_id IN ({string.Join(", ", parameters)})";
        for (var i = 0; i < ids.Length; i++) AddParameter(command, parameters[i], ids[i]);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<SysNotice>> ReadRowsAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<SysNotice>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) rows.Add(Map(reader));
        return rows;
    }

    private static SysNotice Map(DbDataReader reader) => new()
    {
        NoticeId = Convert.ToInt64(reader["notice_id"], CultureInfo.InvariantCulture),
        NoticeTitle = ReadString(reader, "notice_title"),
        NoticeType = ReadString(reader, "notice_type"),
        NoticeContent = ReadString(reader, "notice_content"),
        Status = ReadString(reader, "status"),
        CreateBy = ReadString(reader, "create_by"),
        CreateTime = ReadDateTime(reader, "create_time"),
        UpdateBy = ReadString(reader, "update_by"),
        UpdateTime = ReadDateTime(reader, "update_time"),
        Remark = ReadString(reader, "remark"),
        BussId = ReadString(reader, "buss_id"),
        BussName = ReadString(reader, "buss_name"),
        TenantId = reader["tenant_id"] is DBNull ? null : Convert.ToInt64(reader["tenant_id"], CultureInfo.InvariantCulture)
    };

    private static string? ReadString(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToString(reader[column], CultureInfo.InvariantCulture);
    private static DateTime? ReadDateTime(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToDateTime(reader[column], CultureInfo.InvariantCulture);

    private static void AddOptionalInsert(
        DbCommand command, ICollection<string> columns, ICollection<string> values,
        string column, string parameter, string? value)
    {
        if (!string.IsNullOrEmpty(value)) AddInsertIfNotNull(command, columns, values, column, parameter, value);
    }

    private static void AddInsertIfNotNull(
        DbCommand command, ICollection<string> columns, ICollection<string> values,
        string column, string parameter, object? value)
    {
        if (value is null) return;
        columns.Add(column);
        values.Add(parameter);
        AddParameter(command, parameter, value);
    }

    private static void AddUpdate(
        DbCommand command, ICollection<string> sets, string column, string parameter,
        string? value, bool skipEmpty = false)
    {
        if (value is null || skipEmpty && value.Length == 0) return;
        sets.Add($"{column}={parameter}");
        AddParameter(command, parameter, value);
    }

    private static void AddParameters(DbCommand command, IReadOnlyDictionary<string, object> values)
    {
        foreach (var pair in values) AddParameter(command, pair.Key, pair.Value);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
