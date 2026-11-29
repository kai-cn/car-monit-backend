/*
 * @description 使用参数化 ADO.NET SQL 迁移 Java SysUserMapper.selectUserList。
 * @author GPT-6
 * @date 2026-11-29 21:00:00
 * @dependencies System.Data.Common、MySqlConnector
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Infrastructure.Configuration;
using MySqlConnector;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>后台业务 MySQL 用户只读列表仓储。</summary>
/// <param name="connectionFactory">后台业务库连接工厂，不连接交通事实数据库。</param>
public sealed class SysUserRepository(IDbConnectionFactory connectionFactory) : ISysUserRepository
{
    private const string FromSql = """
        FROM sys_user u
        LEFT JOIN sys_dept d ON u.dept_id = d.dept_id
        LEFT JOIN sys_dept d2 ON d.tenant_id = d2.dept_id
        """;

    private const string UserColumns = """
        u.user_id, u.user_no, u.dept_id, u.nick_name, u.user_name, u.email, u.avatar,
        u.phonenumber, u.sex, u.status, u.del_flag, u.login_ip, u.login_date,
        u.create_by, u.create_time, u.remark, u.user_type, u.cert_entity_id,
        u.cert_id, COALESCE(u.buss_id, u.user_name) AS buss_id, u.buss_name,
        u.eps_name, COALESCE(d.tenant_id, -1) AS tenant_id, d2.dept_name AS tenant_name,
        d.sub_code, d.parent_id, d.dept_name, d.order_num, d.leader,
        d.status AS dept_status, u.image_id
        """;

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<SysUser> Rows, long Total)> QueryAsync(
        SysUserQuery query, RuoYiDataScopeFilter dataScope, int pageNum, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var parts = SysUserSqlBuilder.BuildWhere(query, dataScope);
        var safePage = Math.Max(1, pageNum);
        var safeSize = Math.Clamp(pageSize, 1, 200);
        var offset = checked((long)(safePage - 1) * safeSize);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);

        long total;
        await using (var count = connection.CreateCommand())
        {
            count.CommandText = "SELECT COUNT(DISTINCT u.user_id) " + FromSql + parts.WhereClause;
            AddParameters(count, parts.Parameters);
            total = Convert.ToInt64(
                await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
                CultureInfo.InvariantCulture);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + UserColumns + " " + FromSql + parts.WhereClause +
            " ORDER BY u.user_id LIMIT @offset, @pageSize";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@offset", offset);
        AddParameter(command, "@pageSize", safeSize);
        var rows = new List<SysUser>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            rows.Add(Map(reader));
        return (rows, total);
    }

    private static SysUser Map(DbDataReader reader)
    {
        var deptId = ReadNullableLong(reader, "dept_id");
        SysDept? dept = null;
        if (deptId.HasValue)
        {
            dept = new SysDept
            {
                DeptId = deptId,
                ParentId = ReadNullableLong(reader, "parent_id"),
                DeptName = ReadString(reader, "dept_name") ?? "",
                OrderNum = ReadString(reader, "order_num") ?? "0",
                Leader = ReadString(reader, "leader"),
                Status = ReadString(reader, "dept_status") ?? "0",
                SubCode = ReadString(reader, "sub_code"),
                TenantId = ReadNullableLong(reader, "tenant_id")
            };
        }

        return new SysUser
        {
            UserId = ReadNullableLong(reader, "user_id"),
            UserNo = ReadNullableLong(reader, "user_no"),
            DeptId = deptId,
            UserName = ReadString(reader, "user_name"),
            NickName = ReadString(reader, "nick_name"),
            Email = ReadString(reader, "email"),
            Avatar = ReadString(reader, "avatar"),
            Phonenumber = ReadString(reader, "phonenumber"),
            Sex = ReadString(reader, "sex"),
            Status = ReadString(reader, "status"),
            DelFlag = ReadString(reader, "del_flag"),
            LoginIp = ReadString(reader, "login_ip"),
            LoginDate = ReadDateTime(reader, "login_date"),
            CreateBy = ReadString(reader, "create_by"),
            CreateTime = ReadDateTime(reader, "create_time"),
            Remark = ReadString(reader, "remark"),
            UserType = ReadString(reader, "user_type"),
            CertEntityId = ReadString(reader, "cert_entity_id"),
            CertId = ReadString(reader, "cert_id"),
            BussId = ReadString(reader, "buss_id"),
            BussName = ReadString(reader, "buss_name"),
            EpsName = ReadString(reader, "eps_name"),
            TenantId = ReadNullableLong(reader, "tenant_id"),
            TenantName = ReadString(reader, "tenant_name"),
            SubCode = ReadString(reader, "sub_code"),
            Dept = dept,
            DeptName = dept?.DeptName,
            ImageId = ReadString(reader, "image_id")
        };
    }

    private static string? ReadString(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToString(reader[column], CultureInfo.InvariantCulture);

    private static long? ReadNullableLong(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToInt64(reader[column], CultureInfo.InvariantCulture);

    private static DateTime? ReadDateTime(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToDateTime(reader[column], CultureInfo.InvariantCulture);

    private static void AddParameters(DbCommand command, IReadOnlyDictionary<string, object> parameters)
    {
        foreach (var pair in parameters) AddParameter(command, pair.Key, pair.Value);
    }

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    /// <inheritdoc/>
    public async Task<long> InsertAsync(
        SysUserMutation user, string passwordHash, string? actor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureUniqueAsync(connection, transaction, "user_name", "@userName", user.UserName!, null, cancellationToken)
                .ConfigureAwait(false);
            if (!string.IsNullOrEmpty(user.Phonenumber))
                await EnsureUniqueAsync(connection, transaction, "phonenumber", "@phonenumber", user.Phonenumber, null, cancellationToken)
                    .ConfigureAwait(false);
            if (!string.IsNullOrEmpty(user.Email))
                await EnsureUniqueAsync(connection, transaction, "email", "@email", user.Email, null, cancellationToken)
                    .ConfigureAwait(false);

            var department = user.DeptId.HasValue
                ? await ReadDepartmentAsync(connection, transaction, user.DeptId.Value, cancellationToken).ConfigureAwait(false)
                : null;
            if (user.DeptId.HasValue && department is null)
                throw new ArgumentException("所属部门不存在。", nameof(user.DeptId));

            var columns = new List<string>();
            var values = new List<string>();
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            AddInsert(command, columns, values, "user_name", "@userName", user.UserName);
            AddInsert(command, columns, values, "nick_name", "@nickName", user.NickName ?? user.UserName);
            AddInsert(command, columns, values, "password", "@password", passwordHash);
            AddInsert(command, columns, values, "status", "@status", user.Status ?? "0");
            AddInsert(command, columns, values, "user_type", "@userType", user.UserType ?? "1");
            AddInsert(command, columns, values, "del_flag", "@delFlag", "0");
            AddInsert(command, columns, values, "create_by", "@createBy", actor);
            AddInsert(command, columns, values, "user_no", "@userNo", user.UserNo);
            AddInsert(command, columns, values, "dept_id", "@deptId", user.DeptId);
            AddInsert(command, columns, values, "email", "@email", user.Email);
            AddInsert(command, columns, values, "avatar", "@avatar", user.Avatar);
            AddInsert(command, columns, values, "phonenumber", "@phonenumber", user.Phonenumber);
            AddInsert(command, columns, values, "sex", "@sex", user.Sex);
            AddInsert(command, columns, values, "remark", "@remark", user.Remark);
            AddInsert(command, columns, values, "cert_entity_id", "@certEntityId", user.CertEntityId);
            AddInsert(command, columns, values, "cert_id", "@certId", user.CertId);
            AddInsert(command, columns, values, "buss_id", "@bussId", user.BussId);
            AddInsert(command, columns, values, "buss_name", "@bussName", department?.Name ?? user.BussName);
            AddInsert(command, columns, values, "eps_name", "@epsName", user.EpsName);
            AddInsert(command, columns, values, "tenant_id", "@tenantId", department is not null ? department.TenantId : user.TenantId);
            AddInsert(command, columns, values, "image_id", "@imageId", user.ImageId);
            columns.Add("create_time");
            values.Add("sysdate()");
            command.CommandText = $"INSERT INTO sys_user ({string.Join(", ", columns)}) VALUES ({string.Join(", ", values)})";
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

            command.Parameters.Clear();
            command.CommandText = "SELECT LAST_INSERT_ID()";
            var newUserId = Convert.ToInt64(
                await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L,
                CultureInfo.InvariantCulture);
            await InsertUserRelationsAsync(connection, transaction, newUserId, "sys_user_role", "role_id",
                user.RoleIds ?? [], cancellationToken).ConfigureAwait(false);
            await InsertUserRelationsAsync(connection, transaction, newUserId, "sys_user_post", "post_id",
                user.PostIds ?? [], cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return newUserId;
        }
        catch (MySqlException exception) when (exception.Number == 1062)
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw new SysUserConflictException("登录账号、手机号码或邮箱已存在。");
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(
        SysUserMutation user, string? actor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.UserId is not > 0) throw new ArgumentException("修改用户必须提供有效 userId。", nameof(user));
        var userId = user.UserId.Value;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using (var lockCommand = connection.CreateCommand())
            {
                lockCommand.Transaction = transaction;
                lockCommand.CommandText = "SELECT user_id FROM sys_user WHERE user_id=@userId AND del_flag='0' FOR UPDATE";
                AddParameter(lockCommand, "@userId", userId);
                var existing = await lockCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if (existing is null || existing is DBNull)
                {
                    await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    return false;
                }
            }

            if (!string.IsNullOrEmpty(user.Phonenumber))
                await EnsureUniqueAsync(connection, transaction, "phonenumber", "@phonenumber",
                    user.Phonenumber, userId, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(user.Email))
                await EnsureUniqueAsync(connection, transaction, "email", "@email",
                    user.Email, userId, cancellationToken).ConfigureAwait(false);

            var department = user.DeptId.HasValue
                ? await ReadDepartmentAsync(connection, transaction, user.DeptId.Value, cancellationToken).ConfigureAwait(false)
                : null;
            if (user.DeptId.HasValue && department is null)
                throw new ArgumentException("所属部门不存在。", nameof(user.DeptId));

            await DeleteUserRelationsAsync(connection, transaction, "sys_user_role", userId, cancellationToken)
                .ConfigureAwait(false);
            await DeleteUserRelationsAsync(connection, transaction, "sys_user_post", userId, cancellationToken)
                .ConfigureAwait(false);
            await InsertUserRelationsAsync(connection, transaction, userId, "sys_user_role", "role_id",
                user.RoleIds ?? [], cancellationToken).ConfigureAwait(false);
            await InsertUserRelationsAsync(connection, transaction, userId, "sys_user_post", "post_id",
                user.PostIds ?? [], cancellationToken).ConfigureAwait(false);

            var sets = new List<string>();
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            AddUpdate(command, sets, "user_no", "@userNo", user.UserNo);
            AddUpdate(command, sets, "dept_id", "@deptId", user.DeptId);
            AddUpdate(command, sets, "user_name", "@userName", user.UserName, skipEmpty: true);
            AddUpdate(command, sets, "nick_name", "@nickName", user.NickName, skipEmpty: true);
            AddUpdate(command, sets, "user_type", "@userType", user.UserType);
            AddUpdate(command, sets, "email", "@email", user.Email);
            AddUpdate(command, sets, "avatar", "@avatar", user.Avatar);
            AddUpdate(command, sets, "phonenumber", "@phonenumber", user.Phonenumber);
            AddUpdate(command, sets, "sex", "@sex", user.Sex);
            AddUpdate(command, sets, "status", "@status", user.Status);
            AddUpdate(command, sets, "remark", "@remark", user.Remark);
            AddUpdate(command, sets, "cert_entity_id", "@certEntityId", user.CertEntityId);
            AddUpdate(command, sets, "cert_id", "@certId", user.CertId);
            AddUpdate(command, sets, "buss_id", "@bussId", user.BussId);
            AddUpdate(command, sets, "buss_name", "@bussName", department?.Name ?? user.BussName);
            AddUpdate(command, sets, "eps_name", "@epsName", user.EpsName);
            AddUpdate(command, sets, "tenant_id", "@tenantId", department is not null ? department.TenantId : user.TenantId);
            AddUpdate(command, sets, "image_id", "@imageId", user.ImageId);
            AddUpdate(command, sets, "update_by", "@updateBy", actor);
            sets.Add("update_time=sysdate()");
            AddParameter(command, "@userId", userId);
            command.CommandText = $"UPDATE sys_user SET {string.Join(", ", sets)} WHERE user_id=@userId AND del_flag='0'";
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (MySqlException exception) when (exception.Number == 1062)
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw new SysUserConflictException("登录账号、手机号码或邮箱已存在。");
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(
        IReadOnlyList<long> userIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        var ids = userIds.Where(id => id > 0).Distinct().ToArray();
        if (ids.Length == 0) return 0;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var placeholders = ids.Select((_, index) => $"@userId{index}").ToArray();
            await DeleteUserRelationsAsync(connection, transaction, "sys_user_role", ids, cancellationToken)
                .ConfigureAwait(false);
            await DeleteUserRelationsAsync(connection, transaction, "sys_user_post", ids, cancellationToken)
                .ConfigureAwait(false);
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"UPDATE sys_user SET del_flag='1', update_time=sysdate() WHERE user_id IN ({string.Join(", ", placeholders)})";
            AddIdParameters(command, "@userId", ids);
            var affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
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
    public async Task<bool> ChangeStatusAsync(
        long userId, string status, string? actor, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE sys_user SET status=@status, update_by=@updateBy, update_time=sysdate()
            WHERE user_id=@userId AND del_flag='0'
            """;
        AddParameter(command, "@status", status);
        AddParameter(command, "@updateBy", actor);
        AddParameter(command, "@userId", userId);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc/>
    public async Task<bool> ResetPasswordAsync(
        long userId, string passwordHash, string? actor, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE sys_user SET password=@password, update_by=@updateBy, update_time=sysdate()
            WHERE user_id=@userId AND del_flag='0'
            """;
        AddParameter(command, "@password", passwordHash);
        AddParameter(command, "@updateBy", actor);
        AddParameter(command, "@userId", userId);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    private static async Task EnsureUniqueAsync(
        DbConnection connection, DbTransaction transaction, string column, string parameterName,
        string value, long? exceptUserId, CancellationToken cancellationToken)
    {
        // NOTE: column 和参数名仅由仓储内部常量调用方提供，不接受请求 SQL 片段。
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT user_id FROM sys_user WHERE {column}={parameterName} AND del_flag='0' LIMIT 1 FOR UPDATE";
        AddParameter(command, parameterName, value);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var found = Convert.ToInt64(reader["user_id"], CultureInfo.InvariantCulture);
            if (exceptUserId != found)
            {
                var message = column switch
                {
                    "user_name" => $"登录账号“{value}”已存在。",
                    "phonenumber" => $"手机号码“{value}”已存在。",
                    "email" => $"邮箱“{value}”已存在。",
                    _ => "用户唯一字段已存在。"
                };
                throw new SysUserConflictException(message);
            }
        }
    }

    private static async Task<UserDepartment?> ReadDepartmentAsync(
        DbConnection connection, DbTransaction transaction, long deptId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT dept_name, tenant_id FROM sys_dept WHERE dept_id=@deptId AND del_flag='0' LIMIT 1 FOR UPDATE";
        AddParameter(command, "@deptId", deptId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) return null;
        var name = reader["dept_name"] is DBNull ? "" :
            Convert.ToString(reader["dept_name"], CultureInfo.InvariantCulture) ?? "";
        long? tenantId = reader["tenant_id"] is DBNull ? null :
            Convert.ToInt64(reader["tenant_id"], CultureInfo.InvariantCulture);
        return new UserDepartment(name, tenantId);
    }

    private static async Task DeleteUserRelationsAsync(
        DbConnection connection, DbTransaction transaction, string table, long userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"DELETE FROM {table} WHERE user_id=@userId";
        AddParameter(command, "@userId", userId);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task DeleteUserRelationsAsync(
        DbConnection connection, DbTransaction transaction, string table, IReadOnlyList<long> userIds,
        CancellationToken cancellationToken)
    {
        if (userIds.Count == 0) return;
        var placeholders = userIds.Select((_, index) => $"@userId{index}").ToArray();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"DELETE FROM {table} WHERE user_id IN ({string.Join(", ", placeholders)})";
        AddIdParameters(command, "@userId", userIds);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task InsertUserRelationsAsync(
        DbConnection connection, DbTransaction transaction, long userId, string table, string valueColumn,
        IReadOnlyList<long> values, CancellationToken cancellationToken)
    {
        // NOTE: table/column names are internal call-site constants; values are always database parameters.
        foreach (var value in values.Where(id => id > 0).Distinct())
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"INSERT INTO {table}(user_id, {valueColumn}) VALUES (@userId, @value)";
            AddParameter(command, "@userId", userId);
            AddParameter(command, "@value", value);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static void AddInsert(
        DbCommand command, ICollection<string> columns, ICollection<string> values,
        string column, string parameter, object? value)
    {
        if (value is null) return;
        columns.Add(column);
        values.Add(parameter);
        AddParameter(command, parameter, value);
    }

    private static void AddUpdate(
        DbCommand command, ICollection<string> sets, string column, string parameter, object? value,
        bool skipEmpty = false)
    {
        if (value is null || skipEmpty && value is string text && text.Length == 0) return;
        sets.Add($"{column}={parameter}");
        AddParameter(command, parameter, value);
    }

    private static void AddIdParameters(DbCommand command, string prefix, IReadOnlyList<long> ids)
    {
        for (var index = 0; index < ids.Count; index++)
            AddParameter(command, $"{prefix}{index}", ids[index]);
    }

    private sealed record UserDepartment(string Name, long? TenantId);

}
