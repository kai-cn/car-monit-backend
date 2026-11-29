/*
 * @description 以有界 Channel 异步写入 Java sys_logininfor 登录审计表。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Data.Common;
using System.Threading.Channels;
using CarMonit.Application.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Security;

/// <summary>将登录审计写入 MySQL；记录失败不会影响认证结果。</summary>
/// <param name="connectionFactory">后台业务 MySQL 连接工厂。</param>
/// <param name="httpContextAccessor">捕获本次请求 IP 和 User-Agent。</param>
/// <param name="logger">后台队列异常及丢弃记录日志。</param>
public sealed class RuoYiLoginAuditQueue(
    IDbConnectionFactory connectionFactory,
    IHttpContextAccessor httpContextAccessor,
    ILogger<RuoYiLoginAuditQueue> logger) : BackgroundService, IRuoYiLoginAudit
{
    private readonly Channel<LoginAuditEntry> _entries = Channel.CreateBounded<LoginAuditEntry>(
        new BoundedChannelOptions(2048)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });

    /// <inheritdoc/>
    public Task RecordAsync(
        string username, string status, string message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(status);
        ArgumentNullException.ThrowIfNull(message);

        var request = httpContextAccessor.HttpContext;
        var userAgent = request?.Request.Headers["User-Agent"].ToString() ?? "";
        var isSuccess = status is "Success" or "Logout" or "Register";
        var entry = new LoginAuditEntry(
            username,
            isSuccess ? "0" : "1",
            request?.Connection.RemoteIpAddress?.ToString() ?? "",
            "",
            DetectBrowser(userAgent),
            DetectOperatingSystem(userAgent),
            message);

        if (!_entries.Writer.TryWrite(entry))
        {
            logger.LogWarning("登录审计队列已满，丢弃一条登录记录。UserName={UserName}, Status={Status}",
                username, status);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var entry in _entries.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await PersistAsync(entry, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // Java AsyncFactory 在独立 TimerTask 中落库；异常隔离，不能回滚登录会话。
                logger.LogError(exception, "写入 sys_logininfor 失败，UserName={UserName}", entry.UserName);
            }
        }
    }

    private async Task PersistAsync(LoginAuditEntry entry, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO sys_logininfor
                (user_name, status, ipaddr, login_location, browser, os, msg, login_time)
            VALUES
                (@userName, @status, @ipaddr, @loginLocation, @browser, @os, @message, NOW())
            """;
        AddParameter(command, "@userName", entry.UserName);
        AddParameter(command, "@status", entry.Status);
        AddParameter(command, "@ipaddr", entry.IpAddress);
        AddParameter(command, "@loginLocation", entry.LoginLocation);
        AddParameter(command, "@browser", entry.Browser);
        AddParameter(command, "@os", entry.OperatingSystem);
        AddParameter(command, "@message", entry.Message);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void AddParameter(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static string DetectBrowser(string userAgent)
    {
        if (userAgent.Contains("Edg/", StringComparison.OrdinalIgnoreCase)) return "Edge";
        if (userAgent.Contains("Chrome/", StringComparison.OrdinalIgnoreCase)) return "Chrome";
        if (userAgent.Contains("Firefox/", StringComparison.OrdinalIgnoreCase)) return "Firefox";
        if (userAgent.Contains("Safari/", StringComparison.OrdinalIgnoreCase)) return "Safari";
        if (userAgent.Contains("MSIE", StringComparison.OrdinalIgnoreCase) ||
            userAgent.Contains("Trident/", StringComparison.OrdinalIgnoreCase)) return "Internet Explorer";
        return "Unknown";
    }

    private static string DetectOperatingSystem(string userAgent)
    {
        if (userAgent.Contains("Windows", StringComparison.OrdinalIgnoreCase)) return "Windows";
        if (userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase)) return "Android";
        if (userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase) ||
            userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase)) return "iOS";
        if (userAgent.Contains("Mac OS", StringComparison.OrdinalIgnoreCase)) return "Mac OS";
        if (userAgent.Contains("Linux", StringComparison.OrdinalIgnoreCase)) return "Linux";
        return "Unknown";
    }

    private sealed record LoginAuditEntry(
        string UserName, string Status, string IpAddress, string LoginLocation,
        string Browser, string OperatingSystem, string Message);
}
