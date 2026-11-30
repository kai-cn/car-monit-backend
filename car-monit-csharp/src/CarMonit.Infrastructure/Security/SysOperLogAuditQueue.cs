/*
 * @description 使用有界 Channel 异步写入 sys_oper_log，停机时排空队列并重试暂时性错误。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Threading.Channels;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Security;

/// <summary>单消费者有界审计队列；失败记录有限次数重试，不阻塞 MVC 响应线程。</summary>
/// <param name="writer">MySQL 审计持久化端口。</param>
/// <param name="logger">队列满和落库失败日志。</param>
public sealed class SysOperLogAuditQueue(
    ISysOperLogWriter writer,
    ILogger<SysOperLogAuditQueue> logger) : BackgroundService, ISysOperLogAudit
{
    private readonly Channel<SysOperLog> _entries = Channel.CreateBounded<SysOperLog>(
        new BoundedChannelOptions(4096)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });

    /// <inheritdoc/>
    public bool TryEnqueue(SysOperLog entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        cancellationToken.ThrowIfCancellationRequested();
        return _entries.Writer.TryWrite(entry);
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var entry in _entries.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
            {
                try
                {
                    await PersistWithRetryAsync(entry, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    // NOTE: 当前条目尚未确认落库，关机流程用非取消令牌再尝试一次。
                    await PersistWithRetryAsync(entry, CancellationToken.None).ConfigureAwait(false);
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // NOTE: Host 关机时在 finally 尽力排空已入队记录。
        }
        finally
        {
            while (_entries.Reader.TryRead(out var pending))
            {
                await PersistWithRetryAsync(pending, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _entries.Writer.TryComplete();
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task PersistWithRetryAsync(SysOperLog entry, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await writer.InsertAsync(entry, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                if (attempt == 3)
                {
                    logger.LogError(exception,
                        "sys_oper_log 重试耗尽，丢弃审计记录；OperUrl={OperUrl}", entry.OperUrl);
                    return;
                }

                logger.LogWarning(exception,
                    "写入 sys_oper_log 失败，将重试；Attempt={Attempt} OperUrl={OperUrl}",
                    attempt, entry.OperUrl);
                await Task.Delay(TimeSpan.FromMilliseconds(100 * attempt), cancellationToken)
                    .ConfigureAwait(false);
            }
        }
    }
}
