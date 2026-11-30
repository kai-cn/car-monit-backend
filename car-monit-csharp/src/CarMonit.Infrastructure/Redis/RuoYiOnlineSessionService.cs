/*
 * @description 通过 Redis SCAN 枚举 Java login_tokens:* 会话，映射在线用户并支持强制注销。
 * @author GPT-6
 * @date 2026-11-30
 * @dependencies StackExchange.Redis
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;
using CarMonit.Infrastructure.Security;
using CarMonit.Infrastructure.Redis;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>RuoYi 在线用户服务；禁止使用 Redis KEYS 命令阻塞共享缓存实例。</summary>
/// <param name="multiplexer">Redis 多路复用连接。</param>
/// <param name="options">Redis 数据库配置。</param>
/// <param name="logger">记录扫描节点失败和被限制的扫描规模。</param>
public sealed class RuoYiOnlineSessionService(
    IConnectionMultiplexer multiplexer,
    IOptions<RedisSharingOptions> options,
    ILogger<RuoYiOnlineSessionService> logger) : IRuoYiOnlineSessionService
{
    private const int ScanPageSize = 500;
    private const int MaxScannedKeys = 50_000;
    private const int MaxReturnedSessions = 5_000;
    private readonly int _database = options.Value.Database;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysUserOnline>> QueryAsync(
        string? ipaddr,
        string? userName,
        CancellationToken cancellationToken = default)
    {
        var ipFilter = string.IsNullOrWhiteSpace(ipaddr) ? null : ipaddr.Trim();
        var userFilter = string.IsNullOrWhiteSpace(userName) ? null : userName.Trim();
        var now = DateTimeOffset.UtcNow;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sessions = new List<SysUserOnline>();
        var scanned = 0;

        foreach (var endpoint in multiplexer.GetEndPoints(configuredOnly: true))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var server = multiplexer.GetServer(endpoint);
            if (!server.IsConnected)
            {
                continue;
            }

            try
            {
                // NOTE: IServer.Keys 使用 SCAN/游标分批遍历；绝不发出 Redis KEYS login_tokens:*。
                foreach (var key in server.Keys(
                             _database,
                             pattern: "login_tokens:*",
                             pageSize: ScanPageSize,
                             flags: CommandFlags.DemandMaster))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    scanned++;
                    if (scanned > MaxScannedKeys)
                    {
                        logger.LogWarning(
                            "在线会话扫描达到安全上限 {MaxScannedKeys}；返回已收集会话的前 {MaxReturnedSessions} 条",
                            MaxScannedKeys,
                            MaxReturnedSessions);
                        return SortAndCap(sessions);
                    }

                    var keyText = key.ToString();
                    const string prefix = "login_tokens:";
                    if (!keyText.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var uuid = keyText[prefix.Length..];
                    if (uuid.Length == 0 || !Guid.TryParse(uuid, out _) &&
                        !(uuid.Length == 32 && uuid.All(Uri.IsHexDigit)))
                    {
                        continue;
                    }
                    if (!seen.Add(uuid))
                    {
                        continue;
                    }

                    var value = await multiplexer.GetDatabase(_database).StringGetAsync(key)
                        .WaitAsync(cancellationToken).ConfigureAwait(false);
                    if (value.IsNull)
                    {
                        continue;
                    }

                    if (!RuoYiOnlineSessionReader.TryRead(value.ToString(), uuid, now, out var session) ||
                        session is null)
                    {
                        continue;
                    }

                    // 与 Java StringUtils.equals 保持精确匹配，不将在线用户账号/IP 改成模糊匹配。
                    if (ipFilter is not null &&
                        !string.Equals(session.Ipaddr, ipFilter, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (userFilter is not null &&
                        !string.Equals(session.UserName, userFilter, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    sessions.Add(session);
                    if (sessions.Count >= MaxReturnedSessions)
                    {
                        logger.LogWarning("在线用户返回结果达到安全上限 {MaxReturnedSessions}", MaxReturnedSessions);
                        return SortAndCap(sessions);
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (RedisException exception)
            {
                logger.LogError(exception, "Redis 在线会话扫描失败；Endpoint={Endpoint}", endpoint);
                throw new InvalidOperationException("Redis 在线会话扫描失败，无法完整列出在线用户。", exception);
            }
        }

        return SortAndCap(sessions);
    }

    /// <inheritdoc/>
    public async Task<bool> ForceLogoutAsync(string tokenId, CancellationToken cancellationToken = default)
    {
        RuoYiJwtTokenValidator.ValidateSessionUuid(tokenId);
        cancellationToken.ThrowIfCancellationRequested();
        var database = multiplexer.GetDatabase(_database);
        return await database.KeyDeleteAsync($"login_tokens:{tokenId}")
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static IReadOnlyList<SysUserOnline> SortAndCap(IEnumerable<SysUserOnline> sessions) =>
        sessions.OrderByDescending(session => session.LoginTime)
            .ThenBy(session => session.TokenId, StringComparer.Ordinal)
            .Take(MaxReturnedSessions)
            .ToArray();
}
