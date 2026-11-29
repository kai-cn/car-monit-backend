/*
 * @description 使用参数化 ADO.NET SQL 迁移 Java SysPostMapper，并保护已分配岗位的批量删除事务。
 * @author GPT-6
 * @date 2026-11-29 20:45:00
 * @dependencies System.Data.Common、MySqlConnector
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>后台 MySQL sys_post 与 sys_user_post 仓储。</summary>
/// <param name="connectionFactory">后台业务 MySQL 连接工厂，不访问 GaussDB 交通事实表。</param>
public sealed class SysPostRepository(IDbConnectionFactory connectionFactory) : ISysPostRepository
{
    private const string Columns =
        "post_id, post_code, post_name, post_sort, status, create_by, create_time, remark";

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<SysPost> Rows, long Total)> QueryAsync(
        SysPostQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var parts = SysPostSqlBuilder.BuildWhere(query);
        var offset = checked((long)(pageNum - 1) * pageSize);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);

        long total;
        await using (var countCommand = connection.CreateCommand())
        {
            countCommand.CommandText = "SELECT COUNT(1) FROM sys_post" + parts.WhereClause;
            AddParameters(countCommand, parts.Parameters);
            var value = await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            total = Convert.ToInt64(value ?? 0L, CultureInfo.InvariantCulture);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_post{parts.WhereClause} LIMIT @offset, @pageSize";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@offset", offset);
        AddParameter(command, "@pageSize", pageSize);
        var rows = await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
        return (rows, total);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysPost>> QueryAllAsync(
        SysPostQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var parts = SysPostSqlBuilder.BuildWhere(query);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_post{parts.WhereClause}";
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysPost>> FindAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_post";
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<SysPost?> FindByIdAsync(long postId, CancellationToken cancellationToken = default) =>
        await FindOneAsync(
            $"SELECT {Columns} FROM sys_post WHERE post_id=@postId",
            "@postId", postId, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<SysPost?> FindByNameAsync(string postName, CancellationToken cancellationToken = default) =>
        await FindOneAsync(
            $"SELECT {Columns} FROM sys_post WHERE post_name=@postName LIMIT 1",
            "@postName", postName, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<SysPost?> FindByCodeAsync(string postCode, CancellationToken cancellationToken = default) =>
        await FindOneAsync(
            $"SELECT {Columns} FROM sys_post WHERE post_code=@postCode LIMIT 1",
            "@postCode", postCode, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<long>> FindPostIdsByUserAsync(
        long userId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.post_id
            FROM sys_post p
            LEFT JOIN sys_user_post up ON up.post_id = p.post_id
            LEFT JOIN sys_user u ON u.user_id = up.user_id
            WHERE u.user_id = @userId
            """;
        AddParameter(command, "@userId", userId);
        var result = new List<long>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            result.Add(Convert.ToInt64(reader["post_id"], CultureInfo.InvariantCulture));
        return result;
    }

    /// <inheritdoc/>
    public async Task<long> InsertAsync(SysPost post, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(post);
        var columns = new List<string>();
        var values = new List<string>();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var command = connection.CreateCommand();

        if (post.PostId is > 0)
            AddInsertValue(command, columns, values, "post_id", "@postId", post.PostId.Value);
        AddInsertValue(command, columns, values, "post_code", "@postCode", post.PostCode);
        AddInsertValue(command, columns, values, "post_name", "@postName", post.PostName);
        AddInsertValue(command, columns, values, "post_sort", "@postSort", post.PostSort);
        if (!string.IsNullOrEmpty(post.Status))
            AddInsertValue(command, columns, values, "status", "@status", post.Status);
        if (!string.IsNullOrEmpty(post.Remark))
            AddInsertValue(command, columns, values, "remark", "@remark", post.Remark);
        if (!string.IsNullOrEmpty(post.CreateBy))
            AddInsertValue(command, columns, values, "create_by", "@createBy", post.CreateBy);

        columns.Add("create_time");
        values.Add("sysdate()");
        command.CommandText =
            $"INSERT INTO sys_post({string.Join(", ", columns)}) VALUES({string.Join(", ", values)})";
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (post.PostId is > 0) return post.PostId.Value;

        command.Parameters.Clear();
        command.CommandText = "SELECT LAST_INSERT_ID()";
        var generated = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(generated ?? 0L, CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysPost post, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(post);
        if (post.PostId is not > 0) throw new ArgumentException("修改岗位必须提供 postId。", nameof(post));

        var sets = new List<string>();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var command = connection.CreateCommand();

        AddUpdateValue(command, sets, "post_code", "@postCode", post.PostCode);
        AddUpdateValue(command, sets, "post_name", "@postName", post.PostName);
        AddUpdateValue(command, sets, "post_sort", "@postSort", post.PostSort);
        AddUpdateValue(command, sets, "status", "@status", post.Status);
        if (post.Remark is not null)
            AddUpdateValue(command, sets, "remark", "@remark", post.Remark);
        if (!string.IsNullOrEmpty(post.UpdateBy))
            AddUpdateValue(command, sets, "update_by", "@updateBy", post.UpdateBy);
        sets.Add("update_time = sysdate()");
        AddParameter(command, "@postId", post.PostId.Value);
        command.CommandText = $"UPDATE sys_post SET {string.Join(", ", sets)} WHERE post_id=@postId";
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(
        IReadOnlyList<long> postIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(postIds);
        var ids = postIds.Where(id => id > 0).Distinct().ToArray();
        if (ids.Length == 0) return 0;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        var placeholders = ids.Select((_, index) => $"@postId{index}").ToArray();
        try
        {
            var names = new Dictionary<long, string>();
            await using (var lockCommand = connection.CreateCommand())
            {
                lockCommand.Transaction = transaction;
                lockCommand.CommandText =
                    $"SELECT post_id, post_name FROM sys_post WHERE post_id IN ({string.Join(", ", placeholders)}) FOR UPDATE";
                AddIdParameters(lockCommand, ids);
                await using var reader = await lockCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    names[Convert.ToInt64(reader["post_id"], CultureInfo.InvariantCulture)] =
                        Convert.ToString(reader["post_name"], CultureInfo.InvariantCulture) ?? "";
            }

            foreach (var id in ids)
            {
                await using var countCommand = connection.CreateCommand();
                countCommand.Transaction = transaction;
                countCommand.CommandText = "SELECT COUNT(1) FROM sys_user_post WHERE post_id=@postId";
                AddParameter(countCommand, "@postId", id);
                var value = await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if (Convert.ToInt64(value ?? 0L, CultureInfo.InvariantCulture) > 0)
                {
                    var name = names.TryGetValue(id, out var valueName) ? valueName : id.ToString(CultureInfo.InvariantCulture);
                    throw new SysPostInUseException(name);
                }
            }

            await using var deleteCommand = connection.CreateCommand();
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText =
                $"DELETE FROM sys_post WHERE post_id IN ({string.Join(", ", placeholders)})";
            AddIdParameters(deleteCommand, ids);
            var affected = await deleteCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return affected;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<SysPost?> FindOneAsync(
        string sql, string parameterName, object value, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, parameterName, value);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    private static async Task<IReadOnlyList<SysPost>> ReadRowsAsync(
        DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<SysPost>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            rows.Add(Map(reader));
        return rows;
    }

    private static SysPost Map(DbDataReader reader) => new()
    {
        PostId = Convert.ToInt64(reader["post_id"], CultureInfo.InvariantCulture),
        PostCode = Convert.ToString(reader["post_code"], CultureInfo.InvariantCulture) ?? "",
        PostName = Convert.ToString(reader["post_name"], CultureInfo.InvariantCulture) ?? "",
        PostSort = Convert.ToString(reader["post_sort"], CultureInfo.InvariantCulture) ?? "0",
        Status = Convert.ToString(reader["status"], CultureInfo.InvariantCulture) ?? "0",
        CreateBy = reader["create_by"] is DBNull ? null :
            Convert.ToString(reader["create_by"], CultureInfo.InvariantCulture),
        CreateTime = reader["create_time"] is DBNull ? null :
            Convert.ToDateTime(reader["create_time"], CultureInfo.InvariantCulture),
        Remark = reader["remark"] is DBNull ? null :
            Convert.ToString(reader["remark"], CultureInfo.InvariantCulture)
    };

    private static void AddInsertValue(
        DbCommand command, ICollection<string> columns, ICollection<string> values,
        string column, string parameter, object value)
    {
        columns.Add(column);
        values.Add(parameter);
        AddParameter(command, parameter, value);
    }

    private static void AddUpdateValue(
        DbCommand command, ICollection<string> sets, string column, string parameter, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        sets.Add($"{column}={parameter}");
        AddParameter(command, parameter, value);
    }

    private static void AddIdParameters(DbCommand command, IReadOnlyList<long> ids)
    {
        for (var index = 0; index < ids.Count; index++)
            AddParameter(command, $"@postId{index}", ids[index]);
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
