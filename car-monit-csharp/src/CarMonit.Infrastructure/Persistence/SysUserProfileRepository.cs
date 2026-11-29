/*
 * @description 使用参数化 ADO.NET SQL 迁移 Java SysProfileController 需要的个人资料更新和岗位组读取。
 * @author GPT-6
 * @date 2026-11-29 22:55:00
 * @dependencies System.Data.Common、MySqlConnector
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>sys_user 个人资料独立仓储，不会替换用户的角色/岗位关联关系。</summary>
/// <param name="connectionFactory">后台业务 MySQL 连接工厂。</param>
public sealed class SysUserProfileRepository(IDbConnectionFactory connectionFactory) : ISysUserProfileRepository
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> FindPostNamesAsync(
        long userId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.post_name
            FROM sys_post p
            INNER JOIN sys_user_post up ON up.post_id = p.post_id
            INNER JOIN sys_user u ON u.user_id = up.user_id
            WHERE u.user_id = @userId
            """;
        AddParameter(command, "@userId", userId);
        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            if (reader["post_name"] is not DBNull)
                names.Add(Convert.ToString(reader["post_name"], CultureInfo.InvariantCulture) ?? "");
        }
        return names;
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateProfileAsync(
        long userId, SysUserProfileUpdate update, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));

        var sets = new List<string>();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using (var lockCommand = connection.CreateCommand())
            {
                lockCommand.Transaction = transaction;
                lockCommand.CommandText = "SELECT user_id FROM sys_user WHERE user_id=@userId AND del_flag='0' FOR UPDATE";
                AddParameter(lockCommand, "@userId", userId);
                var found = await lockCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if (found is null || found is DBNull)
                {
                    await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    return false;
                }
            }

            if (!string.IsNullOrEmpty(update.Phonenumber))
                await EnsureUniqueAsync(connection, transaction, "phonenumber", update.Phonenumber, userId, cancellationToken)
                    .ConfigureAwait(false);
            if (!string.IsNullOrEmpty(update.Email))
                await EnsureUniqueAsync(connection, transaction, "email", update.Email, userId, cancellationToken)
                    .ConfigureAwait(false);

            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            AddUpdate(command, sets, "nick_name", "@nickName", update.NickName, skipEmpty: true);
            AddUpdate(command, sets, "email", "@email", update.Email);
            AddUpdate(command, sets, "phonenumber", "@phonenumber", update.Phonenumber);
            AddUpdate(command, sets, "sex", "@sex", update.Sex);
            if (sets.Count == 0)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return true;
            }

            AddParameter(command, "@userId", userId);
            command.CommandText = $"UPDATE sys_user SET {string.Join(", ", sets)} WHERE user_id=@userId";
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (MySqlConnector.MySqlException exception) when (exception.Number == 1062)
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw new SysUserProfileConflictException("手机号码或邮箱已存在。");
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> UpdatePasswordAsync(
        long userId, string userName, string passwordHash, CancellationToken cancellationToken = default)
    {
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE sys_user
            SET password=@password, update_time=NOW()
            WHERE user_id=@userId AND user_name=@userName AND del_flag='0'
            """;
        AddParameter(command, "@password", passwordHash);
        AddParameter(command, "@userId", userId);
        AddParameter(command, "@userName", userName);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    private static async Task EnsureUniqueAsync(
        DbConnection connection, DbTransaction transaction, string column, string value,
        long currentUserId, CancellationToken cancellationToken)
    {
        // NOTE: 列名仅由仓储内部固定调用点提供，不接受 HTTP 请求中的 SQL 片段。
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT user_id FROM sys_user WHERE {column}=@value AND del_flag='0' LIMIT 1 FOR UPDATE";
        AddParameter(command, "@value", value);
        var existing = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing is not DBNull &&
            Convert.ToInt64(existing, CultureInfo.InvariantCulture) != currentUserId)
        {
            var message = column == "phonenumber"
                ? $"修改用户失败，手机号码“{value}”已存在。"
                : $"修改用户失败，邮箱账号“{value}”已存在。";
            throw new SysUserProfileConflictException(message);
        }
    }

    private static void AddUpdate(
        DbCommand command, ICollection<string> sets, string column, string parameter,
        string? value, bool skipEmpty = false)
    {
        if (value is null || skipEmpty && value.Length == 0) return;
        sets.Add($"{column}={parameter}");
        AddParameter(command, parameter, value);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
