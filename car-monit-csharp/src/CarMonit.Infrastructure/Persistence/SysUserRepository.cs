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

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
