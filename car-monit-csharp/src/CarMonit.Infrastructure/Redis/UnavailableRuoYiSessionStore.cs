/*
 * @description Redis 未启用时 fail-closed，拒绝 JWT 会话与登录状态访问。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;

namespace CarMonit.Infrastructure.Redis;

/// <summary>无 Redis 时拒绝所有会话和登录状态访问的存储实现。</summary>
public sealed class UnavailableRuoYiSessionStore : IRuoYiSessionStore, IRuoYiLoginStateStore
{
    /// <inheritdoc/>
    public Task<string?> GetAsync(string uuid, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw Unavailable();
    }

    /// <inheritdoc/>
    public Task<bool> CreateAsync(
        string uuid, string json, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw Unavailable();
    }

    /// <inheritdoc/>
    public Task<bool> DeleteAsync(string uuid, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw Unavailable();
    }

    /// <inheritdoc/>
    public Task<bool> TryRefreshAsync(
        string uuid, string expectedJson, string updatedJson,
        TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw Unavailable();
    }

    /// <inheritdoc/>
    public Task<string?> ConsumeCaptchaAsync(string uuid, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw Unavailable();
    }

    /// <inheritdoc/>
    public Task<bool> CreateCaptchaAsync(string uuid, string answer, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw Unavailable();
    }

    /// <inheritdoc/>
    public Task<long> GetPasswordFailureCountAsync(string username, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw Unavailable();
    }

    /// <inheritdoc/>
    public Task<long> IncrementPasswordFailureCountAsync(
        string username, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw Unavailable();
    }

    /// <inheritdoc/>
    public Task ResetPasswordFailureCountAsync(string username, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw Unavailable();
    }

    private static InvalidOperationException Unavailable() =>
        new("Redis 未启用；无法兼容 Java 登录会话、验证码及密码失败计数。");
}
