/*
 * @description 定义 Java RuoYi LoginUser Redis 会话的读取、创建、续期与注销端口。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>直接兼容 Java login_tokens:{uuid} 会话键及 Redis TTL 语义。</summary>
public interface IRuoYiSessionStore
{
    /// <summary>按 Java LOGIN_TOKEN_KEY 规则读取登录会话 JSON。</summary>
    /// <param name="uuid">JWT claim login_user_key 指向的会话 UUID。</param>
    /// <param name="cancellationToken">读取操作取消信号。</param>
    /// <returns>原始 Fastjson JSON 字符串；会话不存在时返回 null。</returns>
    /// <remarks>保留原始 JSON，以免破坏 Fastjson @type 和未知扩展字段。</remarks>
    Task<string?> GetAsync(string uuid, CancellationToken cancellationToken = default);

    /// <summary>为新登录会话创建 Java 兼容 Redis 键。</summary>
    /// <param name="uuid">新生成的 fastUUID。</param>
    /// <param name="json">包含 LoginUser 与 SysUser 的 Fastjson 兼容 JSON。</param>
    /// <param name="ttl">与 Java token.expireTime 一致的缓存 TTL。</param>
    /// <param name="cancellationToken">创建操作取消信号。</param>
    /// <returns>键不存在且创建成功时 true；UUID 冲突时 false。</returns>
    Task<bool> CreateAsync(string uuid, string json, TimeSpan ttl, CancellationToken cancellationToken = default);

    /// <summary>删除登录会话，使已签发 JWT 立即失效。</summary>
    /// <param name="uuid">JWT login_user_key UUID。</param>
    /// <param name="cancellationToken">删除操作取消信号。</param>
    /// <returns>Redis 中存在并删除时 true。</returns>
    Task<bool> DeleteAsync(string uuid, CancellationToken cancellationToken = default);

    /// <summary>仅当 Redis 中会话仍与读到的旧值完全相同时续期。</summary>
    /// <param name="uuid">登录会话 UUID。</param>
    /// <param name="expectedJson">本次认证读取到的原始 JSON。</param>
    /// <param name="updatedJson">只修改 loginTime/expireTime 后、保留其他字段的 JSON。</param>
    /// <param name="ttl">新会话 Redis TTL。</param>
    /// <param name="cancellationToken">续期操作取消信号。</param>
    /// <returns>续期成功时 true；会话已注销或被其他请求更新时 false。</returns>
    /// <remarks>通过 Lua compare-and-set 原子续期，防止登出与刷新竞态复活 token。</remarks>
    Task<bool> TryRefreshAsync(string uuid, string expectedJson, string updatedJson,
        TimeSpan ttl, CancellationToken cancellationToken = default);
}
