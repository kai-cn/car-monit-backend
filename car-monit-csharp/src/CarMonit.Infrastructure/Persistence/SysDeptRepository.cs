/*
 * @description 使用参数化 ADO.NET SQL 迁移 Java SysDeptMapper，并在单一事务内维护机构编码和租户归属。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies System.Data.Common、MySqlConnector
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>后台 MySQL sys_dept 与 sys_role_dept 仓储。</summary>
/// <param name="connectionFactory">后台业务 MySQL 连接工厂；不连接 GaussDB 事实大表。</param>
/// <remarks>
/// 组织树写入会同时维护 sub_code、tree_leavel、ancestors 和 tenant_id。
/// 新增/修改均使用 MySQL 事务；修改父节点时同时重写后代的层级路径，避免旧 Java mapper 注释掉的子树更新导致树关系断裂。
/// </remarks>
public sealed class SysDeptRepository(IDbConnectionFactory connectionFactory) : ISysDeptRepository
{
    private const string Columns = """
        d.dept_id, d.parent_id, d.ancestors, d.dept_name, d.order_num,
        d.leader_id, d.leader, d.fgld_id, d.fgld_name, d.bank_name, d.account,
        d.social_code, d.postal_code, d.address, d.phone, d.email, d.status,
        d.del_flag, d.create_by, d.create_time, d.update_by, d.update_time,
        d.is_zbzg, d.is_uint, d.tree_leavel, d.sub_code, d.dept_jc, d.tenant_id
        """;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysDept>> QueryAsync(
        SysDeptQuery query,
        RuoYiDataScopeFilter dataScope,
        CancellationToken cancellationToken = default)
    {
        var parts = SysDeptSqlBuilder.Build(query, dataScope);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_dept d {parts.WhereClause} ORDER BY d.parent_id, d.order_num";
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<SysDept?> FindByIdAsync(
        long deptId,
        RuoYiDataScopeFilter dataScope,
        CancellationToken cancellationToken = default)
    {
        var rows = await QueryAsync(new SysDeptQuery { DeptId = deptId }, dataScope, cancellationToken)
            .ConfigureAwait(false);
        return rows.FirstOrDefault();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<long>> FindDepartmentIdsByRoleAsync(
        long roleId,
        bool strict,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = strict
            ? """
              SELECT d.dept_id
              FROM sys_dept d
              LEFT JOIN sys_role_dept rd ON d.dept_id = rd.dept_id
              WHERE rd.role_id = @roleId
                AND d.dept_id NOT IN (
                    SELECT child.parent_id
                    FROM sys_dept child
                    INNER JOIN sys_role_dept selected ON child.dept_id = selected.dept_id
                    WHERE selected.role_id = @roleId
                )
              ORDER BY d.parent_id, d.order_num
              """
            : """
              SELECT d.dept_id
              FROM sys_dept d
              LEFT JOIN sys_role_dept rd ON d.dept_id = rd.dept_id
              WHERE rd.role_id = @roleId
              ORDER BY d.parent_id, d.order_num
              """;
        AddParameter(command, "@roleId", roleId);
        var ids = new List<long>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            ids.Add(Convert.ToInt64(reader["dept_id"], CultureInfo.InvariantCulture));
        }
        return ids;
    }

    /// <inheritdoc/>
    public async Task<SysDept?> FindByNameAndParentAsync(
        string name,
        long parentId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM sys_dept d WHERE d.dept_name = @deptName AND d.parent_id = @parentId LIMIT 1";
        AddParameter(command, "@deptName", name);
        AddParameter(command, "@parentId", parentId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc/>
    public Task<int> CountChildrenAsync(long deptId, CancellationToken cancellationToken = default) =>
        ExecuteCountAsync(
            "SELECT COUNT(1) FROM sys_dept WHERE del_flag = '0' AND parent_id = @deptId",
            deptId,
            cancellationToken);

    /// <inheritdoc/>
    public Task<int> CountNormalDescendantsAsync(long deptId, CancellationToken cancellationToken = default) =>
        ExecuteCountAsync(
            "SELECT COUNT(1) FROM sys_dept WHERE status = '0' AND del_flag = '0' AND FIND_IN_SET(@deptId, ancestors)",
            deptId,
            cancellationToken);

    /// <inheritdoc/>
    public Task<int> CountActiveUsersAsync(long deptId, CancellationToken cancellationToken = default) =>
        ExecuteCountAsync(
            "SELECT COUNT(1) FROM sys_user WHERE dept_id = @deptId AND del_flag = '0'",
            deptId,
            cancellationToken);

    /// <inheritdoc/>
    public async Task<long> InsertAsync(SysDept item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var parentId = item.ParentId ?? 0L;
            var parent = parentId == 0
                ? null
                : await ReadByIdAsync(connection, transaction, parentId, forUpdate: true, cancellationToken).ConfigureAwait(false);
            if (parentId != 0 && (parent is null || parent.DelFlag == "2"))
            {
                throw new SysDeptParentNotFoundException("上级部门不存在或已删除。");
            }

            if (parentId == 0)
            {
                item.IsUint = "1";
                item.TreeLeavel = 1;
                item.Ancestors = "0";
            }
            else
            {
                item.TreeLeavel = (parent!.TreeLeavel ?? 1) + 1;
                item.Ancestors = AppendAncestor(parent.Ancestors, parent.DeptId!.Value);
            }

            item.ParentId = parentId;
            item.OrderNum = string.IsNullOrWhiteSpace(item.OrderNum) ? "0" : item.OrderNum.Trim();
            item.Status = string.IsNullOrWhiteSpace(item.Status) ? "0" : item.Status.Trim();
            item.IsUint = string.IsNullOrWhiteSpace(item.IsUint) ? "0" : item.IsUint.Trim();
            item.IsZbzg = string.IsNullOrWhiteSpace(item.IsZbzg) ? "0" : item.IsZbzg.Trim();
            if (item.IsUint == "0") item.IsZbzg = "0";
            if (item.IsUint is not ("0" or "1"))
                throw new ArgumentException("isUint 仅支持 0 或 1。", nameof(item));

            var siblingCount = await CountSiblingsAsync(connection, transaction, parentId, null, cancellationToken)
                .ConfigureAwait(false);
            item.SubCode = BuildSubCode(parent?.SubCode, parentId == 0, siblingCount + 1);

            var id = await InsertRowAsync(connection, transaction, item, cancellationToken).ConfigureAwait(false);
            item.DeptId = id;
            await RefreshTenantForSubtreeAsync(connection, transaction, id, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return id;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysDept item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!item.DeptId.HasValue || item.DeptId <= 0)
            throw new ArgumentException("修改部门必须提供 deptId。", nameof(item));

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var existing = await ReadByIdAsync(connection, transaction, item.DeptId.Value, forUpdate: true, cancellationToken)
                .ConfigureAwait(false);
            if (existing is null || existing.DelFlag == "2")
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                return false;
            }

            var parentId = item.ParentId ?? existing.ParentId ?? 0L;
            if (parentId == item.DeptId.Value)
                throw new SysDeptHierarchyException("上级部门不能是自己。");

            var parent = parentId == 0
                ? null
                : await ReadByIdAsync(connection, transaction, parentId, forUpdate: true, cancellationToken).ConfigureAwait(false);
            if (parentId != 0 && (parent is null || parent.DelFlag == "2"))
                throw new SysDeptParentNotFoundException("上级部门不存在或已删除。");
            if (parent is not null && IsAncestorId(parent.Ancestors, item.DeptId.Value))
                throw new SysDeptHierarchyException("不能将部门移动到自己的下级部门中。");

            var moved = parentId != (existing.ParentId ?? 0L);
            var oldPrefix = existing.SubCode ?? "";
            var newTreeLevel = parentId == 0 ? 1 : (parent!.TreeLeavel ?? 1) + 1;
            var newAncestors = parentId == 0
                ? "0"
                : AppendAncestor(parent!.Ancestors, parent.DeptId!.Value);
            var newSubCode = existing.SubCode;
            if (moved)
            {
                var siblingCount = await CountSiblingsAsync(
                    connection, transaction, parentId, item.DeptId.Value, cancellationToken).ConfigureAwait(false);
                newSubCode = BuildSubCode(parent?.SubCode, parentId == 0, siblingCount + 1);
            }

            var merged = Merge(existing, item);
            merged.ParentId = parentId;
            merged.TreeLeavel = newTreeLevel;
            merged.Ancestors = newAncestors;
            merged.SubCode = newSubCode;
            if (parentId == 0) merged.IsUint = "1";
            if (merged.IsUint == "0") merged.IsZbzg = "0";
            await UpdateRowAsync(connection, transaction, merged, cancellationToken).ConfigureAwait(false);

            if (moved && !string.IsNullOrWhiteSpace(oldPrefix) && !string.IsNullOrWhiteSpace(newSubCode))
            {
                await MoveDescendantPathsAsync(
                    connection, transaction, item.DeptId.Value, oldPrefix, newSubCode,
                    existing.Ancestors ?? "0", newAncestors,
                    newTreeLevel - (existing.TreeLeavel ?? newTreeLevel),
                    cancellationToken).ConfigureAwait(false);
            }

            await RefreshTenantForSubtreeAsync(connection, transaction, item.DeptId.Value, cancellationToken)
                .ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> SoftDeleteAsync(long deptId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE sys_dept SET del_flag = '2' WHERE dept_id = @deptId AND del_flag = '0'";
        AddParameter(command, "@deptId", deptId);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    private static async Task<long> InsertRowAsync(
        DbConnection connection,
        DbTransaction transaction,
        SysDept item,
        CancellationToken cancellationToken)
    {
        var columns = new List<string>();
        var values = new List<string>();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;

        if (item.DeptId.HasValue)
        {
            columns.Add("dept_id");
            values.Add("@deptId");
            AddParameter(command, "@deptId", item.DeptId.Value);
        }

        AddInsertColumn(command, columns, values, "parent_id", "@parentId", item.ParentId ?? 0L);
        AddInsertColumn(command, columns, values, "ancestors", "@ancestors", item.Ancestors ?? "0");
        AddInsertColumn(command, columns, values, "dept_name", "@deptName", item.DeptName.Trim());
        AddInsertColumn(command, columns, values, "order_num", "@orderNum", item.OrderNum);
        AddInsertColumn(command, columns, values, "leader_id", "@leaderId", DbValue(item.LeaderId));
        AddInsertColumn(command, columns, values, "leader", "@leader", DbValue(item.Leader));
        AddInsertColumn(command, columns, values, "fgld_id", "@fgldId", DbValue(item.FgldId));
        AddInsertColumn(command, columns, values, "fgld_name", "@fgldName", DbValue(item.FgldName));
        AddInsertColumn(command, columns, values, "bank_name", "@bankName", DbValue(item.BankName));
        AddInsertColumn(command, columns, values, "account", "@account", DbValue(item.Account));
        AddInsertColumn(command, columns, values, "social_code", "@socialCode", DbValue(item.SocialCode));
        AddInsertColumn(command, columns, values, "postal_code", "@postalCode", DbValue(item.PostalCode));
        AddInsertColumn(command, columns, values, "address", "@address", DbValue(item.Address));
        AddInsertColumn(command, columns, values, "phone", "@phone", DbValue(item.Phone));
        AddInsertColumn(command, columns, values, "email", "@email", DbValue(item.Email));
        AddInsertColumn(command, columns, values, "status", "@status", item.Status);
        AddInsertColumn(command, columns, values, "del_flag", "@delFlag", "0");
        AddInsertColumn(command, columns, values, "create_by", "@createBy", DbValue(item.CreateBy));
        AddInsertColumn(command, columns, values, "is_zbzg", "@isZbzg", item.IsZbzg);
        AddInsertColumn(command, columns, values, "is_uint", "@isUint", item.IsUint);
        AddInsertColumn(command, columns, values, "tree_leavel", "@treeLeavel", item.TreeLeavel ?? 1);
        AddInsertColumn(command, columns, values, "sub_code", "@subCode", item.SubCode ?? "");
        AddInsertColumn(command, columns, values, "dept_jc", "@deptJc", DbValue(item.DeptJc));
        AddInsertColumn(command, columns, values, "tenant_id", "@tenantId", DbValue(item.TenantId));
        command.CommandText = $"INSERT INTO sys_dept ({string.Join(", ", columns)}, create_time) VALUES ({string.Join(", ", values)}, NOW())";
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (item.DeptId.HasValue) return item.DeptId.Value;

        command.Parameters.Clear();
        command.CommandText = "SELECT LAST_INSERT_ID()";
        var generated = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(generated ?? 0L, CultureInfo.InvariantCulture);
    }

    private static async Task UpdateRowAsync(
        DbConnection connection,
        DbTransaction transaction,
        SysDept item,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE sys_dept
            SET parent_id=@parentId, ancestors=@ancestors, dept_name=@deptName,
                order_num=@orderNum, leader_id=@leaderId, leader=@leader,
                fgld_id=@fgldId, fgld_name=@fgldName, bank_name=@bankName,
                account=@account, social_code=@socialCode, postal_code=@postalCode,
                address=@address, phone=@phone, email=@email, status=@status,
                is_zbzg=@isZbzg, is_uint=@isUint, tree_leavel=@treeLeavel,
                sub_code=@subCode, dept_jc=@deptJc, update_by=@updateBy,
                update_time=NOW()
            WHERE dept_id=@deptId
            """;
        AddParameter(command, "@parentId", item.ParentId ?? 0L);
        AddParameter(command, "@ancestors", DbValue(item.Ancestors));
        AddParameter(command, "@deptName", item.DeptName);
        AddParameter(command, "@orderNum", item.OrderNum);
        AddParameter(command, "@leaderId", DbValue(item.LeaderId));
        AddParameter(command, "@leader", DbValue(item.Leader));
        AddParameter(command, "@fgldId", DbValue(item.FgldId));
        AddParameter(command, "@fgldName", DbValue(item.FgldName));
        AddParameter(command, "@bankName", DbValue(item.BankName));
        AddParameter(command, "@account", DbValue(item.Account));
        AddParameter(command, "@socialCode", DbValue(item.SocialCode));
        AddParameter(command, "@postalCode", DbValue(item.PostalCode));
        AddParameter(command, "@address", DbValue(item.Address));
        AddParameter(command, "@phone", DbValue(item.Phone));
        AddParameter(command, "@email", DbValue(item.Email));
        AddParameter(command, "@status", item.Status);
        AddParameter(command, "@isZbzg", item.IsZbzg);
        AddParameter(command, "@isUint", item.IsUint);
        AddParameter(command, "@treeLeavel", item.TreeLeavel ?? 1);
        AddParameter(command, "@subCode", item.SubCode ?? "");
        AddParameter(command, "@deptJc", DbValue(item.DeptJc));
        AddParameter(command, "@updateBy", DbValue(item.UpdateBy));
        AddParameter(command, "@deptId", item.DeptId!.Value);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task MoveDescendantPathsAsync(
        DbConnection connection,
        DbTransaction transaction,
        long movedDeptId,
        string oldPrefix,
        string newPrefix,
        string oldAncestors,
        string newAncestors,
        int levelDelta,
        CancellationToken cancellationToken)
    {
        await using var select = connection.CreateCommand();
        select.Transaction = transaction;
        select.CommandText = """
            SELECT dept_id, ancestors, sub_code, tree_leavel
            FROM sys_dept
            WHERE del_flag='0'
              AND sub_code LIKE CONCAT(@oldPrefix, '-%')
            ORDER BY tree_leavel, dept_id
            FOR UPDATE
            """;
        AddParameter(select, "@oldPrefix", oldPrefix);
        var descendants = new List<(long Id, string Ancestors, string SubCode, int TreeLevel)>();
        await using (var reader = await select.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                descendants.Add((
                    Convert.ToInt64(reader["dept_id"], CultureInfo.InvariantCulture),
                    ReadString(reader, "ancestors") ?? "0",
                    ReadString(reader, "sub_code") ?? "",
                    ReadInt32(reader, "tree_leavel") ?? 1));
            }
        }

        var ancestorBase = SplitAncestors(newAncestors);
        foreach (var child in descendants)
        {
            var suffix = child.SubCode.Length > oldPrefix.Length
                ? child.SubCode[oldPrefix.Length..]
                : "";
            var newChildCode = newPrefix + suffix;
            var oldPath = SplitAncestors(child.Ancestors);
            var movedIndex = oldPath.FindIndex(value =>
                long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id == movedDeptId);
            var newPath = new List<string>(ancestorBase);
            newPath.Add(movedDeptId.ToString(CultureInfo.InvariantCulture));
            if (movedIndex >= 0 && movedIndex + 1 < oldPath.Count)
                newPath.AddRange(oldPath.Skip(movedIndex + 1));
            var newChildAncestors = string.Join(',', newPath);

            await using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE sys_dept
                SET sub_code=@subCode, ancestors=@ancestors, tree_leavel=@treeLeavel, update_time=NOW()
                WHERE dept_id=@deptId
                """;
            AddParameter(update, "@subCode", newChildCode);
            AddParameter(update, "@ancestors", newChildAncestors);
            AddParameter(update, "@treeLeavel", Math.Max(1, child.TreeLevel + levelDelta));
            AddParameter(update, "@deptId", child.Id);
            await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task RefreshTenantForSubtreeAsync(
        DbConnection connection,
        DbTransaction transaction,
        long rootDeptId,
        CancellationToken cancellationToken)
    {
        var rows = new List<(long Id, string IsUnit, string SubCode, int TreeLevel)>();
        await using (var select = connection.CreateCommand())
        {
            select.Transaction = transaction;
            select.CommandText = """
                SELECT dept_id, is_uint, sub_code, tree_leavel
                FROM sys_dept
                WHERE del_flag='0'
                  AND (dept_id=@deptId OR sub_code LIKE CONCAT(@subCode, '-%'))
                ORDER BY tree_leavel, dept_id
                """;
            AddParameter(select, "@deptId", rootDeptId);
            var rootCode = await ReadSubCodeAsync(connection, transaction, rootDeptId, cancellationToken).ConfigureAwait(false);
            AddParameter(select, "@subCode", rootCode);
            await using var reader = await select.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                rows.Add((
                    Convert.ToInt64(reader["dept_id"], CultureInfo.InvariantCulture),
                    ReadString(reader, "is_uint") ?? "0",
                    ReadString(reader, "sub_code") ?? "",
                    ReadInt32(reader, "tree_leavel") ?? 1));
            }
        }

        foreach (var row in rows)
        {
            long? tenantId = row.IsUnit == "1"
                ? row.Id
                : await FindTenantIdAsync(connection, transaction, row.SubCode, cancellationToken).ConfigureAwait(false);
            await using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = "UPDATE sys_dept SET tenant_id=@tenantId WHERE dept_id=@deptId";
            AddParameter(update, "@tenantId", DbValue(tenantId));
            AddParameter(update, "@deptId", row.Id);
            await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<string> ReadSubCodeAsync(
        DbConnection connection, DbTransaction transaction, long deptId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT sub_code FROM sys_dept WHERE dept_id=@deptId";
        AddParameter(command, "@deptId", deptId);
        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    }

    private static async Task<long?> FindTenantIdAsync(
        DbConnection connection,
        DbTransaction transaction,
        string subCode,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT dept_id
            FROM sys_dept
            WHERE del_flag='0' AND is_uint='1'
              AND @subCode LIKE CONCAT(sub_code, '%')
            ORDER BY tree_leavel DESC
            LIMIT 1
            """;
        AddParameter(command, "@subCode", subCode);
        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return value is null or DBNull ? null : Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    private static async Task<int> CountSiblingsAsync(
        DbConnection connection,
        DbTransaction transaction,
        long parentId,
        long? exceptDeptId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = exceptDeptId.HasValue
            ? "SELECT COUNT(1) FROM sys_dept WHERE del_flag='0' AND parent_id=@parentId AND dept_id<>@deptId"
            : "SELECT COUNT(1) FROM sys_dept WHERE del_flag='0' AND parent_id=@parentId";
        AddParameter(command, "@parentId", parentId);
        if (exceptDeptId.HasValue) AddParameter(command, "@deptId", exceptDeptId.Value);
        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt32(value ?? 0, CultureInfo.InvariantCulture);
    }

    private static async Task<SysDept?> ReadByIdAsync(
        DbConnection connection,
        DbTransaction transaction,
        long deptId,
        bool forUpdate,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {Columns} FROM sys_dept d WHERE d.dept_id=@deptId LIMIT 1{(forUpdate ? " FOR UPDATE" : "")}";
        AddParameter(command, "@deptId", deptId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    private async Task<int> ExecuteCountAsync(string sql, long deptId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@deptId", deptId);
        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt32(value ?? 0, CultureInfo.InvariantCulture);
    }

    private static string BuildSubCode(string? parentCode, bool isRoot, int sequence)
    {
        if (sequence <= 0) throw new ArgumentOutOfRangeException(nameof(sequence));
        var suffix = sequence.ToString("D3", CultureInfo.InvariantCulture);
        return isRoot ? suffix : (parentCode ?? throw new InvalidOperationException("父部门缺少 sub_code。")) + "-" + suffix;
    }

    private static bool IsAncestorId(string? ancestors, long deptId) =>
        SplitAncestors(ancestors).Any(value =>
            long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed == deptId);

    private static List<string> SplitAncestors(string? ancestors) =>
        string.IsNullOrWhiteSpace(ancestors)
            ? []
            : ancestors.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private static string AppendAncestor(string? ancestors, long parentId)
    {
        var parts = SplitAncestors(ancestors);
        parts.Add(parentId.ToString(CultureInfo.InvariantCulture));
        return string.Join(',', parts);
    }

    private static SysDept Merge(SysDept existing, SysDept update) => new()
    {
        DeptId = existing.DeptId,
        ParentId = update.ParentId ?? existing.ParentId,
        Ancestors = existing.Ancestors,
        DeptName = string.IsNullOrWhiteSpace(update.DeptName) ? existing.DeptName : update.DeptName.Trim(),
        OrderNum = string.IsNullOrWhiteSpace(update.OrderNum) ? existing.OrderNum : update.OrderNum.Trim(),
        LeaderId = update.LeaderId ?? existing.LeaderId,
        Leader = update.Leader ?? existing.Leader,
        FgldId = update.FgldId ?? existing.FgldId,
        FgldName = update.FgldName ?? existing.FgldName,
        BankName = update.BankName ?? existing.BankName,
        Account = update.Account ?? existing.Account,
        SocialCode = update.SocialCode ?? existing.SocialCode,
        PostalCode = update.PostalCode ?? existing.PostalCode,
        Address = update.Address ?? existing.Address,
        Phone = update.Phone ?? existing.Phone,
        Email = update.Email ?? existing.Email,
        Status = update.Status ?? existing.Status,
        IsZbzg = update.IsZbzg ?? existing.IsZbzg,
        IsUint = update.IsUint ?? existing.IsUint,
        TreeLeavel = existing.TreeLeavel,
        SubCode = existing.SubCode,
        DeptJc = update.DeptJc ?? existing.DeptJc,
        DelFlag = existing.DelFlag,
        TenantId = existing.TenantId,
        CreateBy = existing.CreateBy,
        CreateTime = existing.CreateTime,
        UpdateBy = update.UpdateBy
    };

    private static SysDept Map(DbDataReader reader) => new()
    {
        DeptId = ReadInt64(reader, "dept_id"),
        ParentId = ReadInt64(reader, "parent_id"),
        Ancestors = ReadString(reader, "ancestors"),
        DeptName = ReadString(reader, "dept_name") ?? "",
        OrderNum = ReadString(reader, "order_num") ?? "0",
        LeaderId = ReadInt64(reader, "leader_id"),
        Leader = ReadString(reader, "leader"),
        FgldId = ReadInt64(reader, "fgld_id"),
        FgldName = ReadString(reader, "fgld_name"),
        BankName = ReadString(reader, "bank_name"),
        Account = ReadString(reader, "account"),
        SocialCode = ReadString(reader, "social_code"),
        PostalCode = ReadString(reader, "postal_code"),
        Address = ReadString(reader, "address"),
        Phone = ReadString(reader, "phone"),
        Email = ReadString(reader, "email"),
        Status = ReadString(reader, "status") ?? "0",
        DelFlag = ReadString(reader, "del_flag") ?? "0",
        CreateBy = ReadString(reader, "create_by"),
        CreateTime = ReadDateTime(reader, "create_time"),
        UpdateBy = ReadString(reader, "update_by"),
        UpdateTime = ReadDateTime(reader, "update_time"),
        IsZbzg = ReadString(reader, "is_zbzg") ?? "0",
        IsUint = ReadString(reader, "is_uint") ?? "0",
        TreeLeavel = ReadInt32(reader, "tree_leavel"),
        SubCode = ReadString(reader, "sub_code"),
        DeptJc = ReadString(reader, "dept_jc"),
        TenantId = ReadInt64(reader, "tenant_id")
    };

    private static async Task<IReadOnlyList<SysDept>> ReadRowsAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<SysDept>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            rows.Add(Map(reader));
        return rows;
    }

    private static void AddInsertColumn(
        DbCommand command,
        ICollection<string> columns,
        ICollection<string> values,
        string column,
        string parameterName,
        object value)
    {
        columns.Add(column);
        values.Add(parameterName);
        AddParameter(command, parameterName, value);
    }

    private static void AddParameters(DbCommand command, IReadOnlyDictionary<string, object> parameters)
    {
        foreach (var (key, value) in parameters) AddParameter(command, key, value);
    }

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    private static object DbValue(object? value) => value ?? DBNull.Value;

    private static string? ReadString(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToString(reader[column], CultureInfo.InvariantCulture);

    private static long? ReadInt64(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToInt64(reader[column], CultureInfo.InvariantCulture);

    private static int? ReadInt32(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToInt32(reader[column], CultureInfo.InvariantCulture);

    private static DateTime? ReadDateTime(DbDataReader reader, string column) =>
        reader[column] is DBNull ? null : Convert.ToDateTime(reader[column], CultureInfo.InvariantCulture);
}

/// <summary>请求的父部门不存在或已逻辑删除。</summary>
public sealed class SysDeptParentNotFoundException(string message) : Exception(message);

/// <summary>组织树移动请求会造成自环或无效的层级结构。</summary>
public sealed class SysDeptHierarchyException(string message) : Exception(message);
