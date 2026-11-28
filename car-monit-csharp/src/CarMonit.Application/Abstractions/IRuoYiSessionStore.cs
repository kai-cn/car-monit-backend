/*
 * @description 定义读取和安全续期 Java RuoYi LoginUser Redis 会话的端口。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Application.Abstractions;

/// <summary>读取 Java 登录会话并通过原值比较防止登出后会话被复活。</summary>
public interface IRuoYiSessionStore
{
    /// <summary>按 Java LOGIN_TOKEN_KEY 规则读取登录会话 JSON。</summary>
    /// <param name="uuid">JWT claim login_user_key 指向的会话 UUID。</param>
    /// <param name="cancellationToken">读取操作取消信号。</param>
    /// <returns>原始 Fastjson JSON 字符串；会话不存在时返回 null。</returns>
    /// <exception cref="InvalidOperationException">Redis 未配置或会话存储不可用时抛出。</exception>
    /// <remarks>只读取 login_tokens:{uuid}；不将会话对象重新序列化，避免丢失 Fastjson @type 元数据。</remarks>
    Task<string?> GetAsync(string uuid, CancellationToken cancellationToken = default);

    /// <summary>仅当 Redis 中会话仍与读到的旧值完全相同时续期。</summary>
    /// <param name="uuid">登录会话 UUID。</param>
    /// <param name="expectedJson">本次认证读取到的原始 JSON。</param>
    /// <param name="updatedJson">只修改 loginTime/expireTime 后、保留其他字段和 @type 的 JSON。</param>
    /// <param name="ttl">新会话 Redis TTL。</param>
    /// <param name="cancellationToken">续期操作取消信号。</param>
    /// <returns>续期成功时 true；会话已登出或被其他请求更新时 false。</returns>
    /// <exception cref="InvalidOperationException">Redis 会话存储不可用时抛出。</exception>
    /// <remarks>通过 Lua compare-and-set 原子续期，避免并发登出后重新 SET 会话而复活已撤销 token。</remarks>
    Task<bool> TryRefreshAsync(
        string uuid,
        string expectedJson,
        string updatedJson,
        TimeSpan ttl,
        CancellationToken cancellationToken = default);
}
