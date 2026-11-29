/*
 * @description 表示可安全返回给登录调用方的 RuoYi 凭据或账号状态错误。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Infrastructure.Security;

/// <summary>登录业务拒绝异常；不包含数据库、Redis 或密钥内部信息。</summary>
/// <param name="message">与 Java 登录流程一致的用户提示文本。</param>
public sealed class RuoYiLoginException(string message) : Exception(message);
