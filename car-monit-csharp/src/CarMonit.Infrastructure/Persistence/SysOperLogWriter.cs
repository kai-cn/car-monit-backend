/*
 * @description 将 Java LogAspect 格式的审计记录参数化写入 sys_oper_log。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Data.Common;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>后台 MySQL 操作日志插入仓储。</summary>
/// <param name="connectionFactory">业务库连接工厂。</param>
public sealed class SysOperLogWriter(IDbConnectionFactory connectionFactory) : ISysOperLogWriter
{
    /// <inheritdoc/>
    public async Task InsertAsync(SysOperLog entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO sys_oper_log
                (title, business_type, method, request_method, operator_type, oper_name,
                 dept_name, oper_url, oper_ip, oper_location, oper_param, json_result,
                 status, error_msg, oper_time)
            VALUES
                (@title, @businessType, @method, @requestMethod, @operatorType, @operName,
                 @deptName, @operUrl, @operIp, @operLocation, @operParam, @jsonResult,
                 @status, @errorMsg, @operTime)
            """;
        Add(command, "@title", entry.Title);
        Add(command, "@businessType", entry.BusinessType);
        Add(command, "@method", entry.Method);
        Add(command, "@requestMethod", entry.RequestMethod);
        Add(command, "@operatorType", entry.OperatorType);
        Add(command, "@operName", entry.OperName);
        Add(command, "@deptName", entry.DeptName);
        Add(command, "@operUrl", entry.OperUrl);
        Add(command, "@operIp", entry.OperIp);
        Add(command, "@operLocation", entry.OperLocation);
        Add(command, "@operParam", entry.OperParam);
        Add(command, "@jsonResult", entry.JsonResult);
        Add(command, "@status", entry.Status);
        Add(command, "@errorMsg", entry.ErrorMsg);
        Add(command, "@operTime", entry.OperTime ?? DateTime.Now);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void Add(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
