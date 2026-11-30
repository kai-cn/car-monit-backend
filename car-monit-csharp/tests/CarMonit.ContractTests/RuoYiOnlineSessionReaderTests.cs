/*
 * @description 验证 Java Fastjson LoginUser 的在线用户字段映射和过期过滤。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Infrastructure.Security;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>在线会话解析与兼容契约测试。</summary>
[TestFixture]
public sealed class RuoYiOnlineSessionReaderTests
{
    private const string Uuid = "e4216a18-461a-46e0-8f2e-f7c86b13b8c2";

    /// <summary>验证根 LoginUser 和嵌套 SysUser.dept 字段映射为 SysUserOnline。</summary>
    [Test]
    public void TryRead_MapsJavaFastJsonLoginUser()
    {
        var now = DateTimeOffset.UtcNow;
        var json = $$"""
        {
          "@type": "com.ruoyi.common.core.domain.model.LoginUser",
          "token": "{{Uuid}}",
          "sessionId": "session-abc",
          "loginTime": {{now.ToUnixTimeMilliseconds()}},
          "expireTime": {{now.AddMinutes(60).ToUnixTimeMilliseconds()}},
          "ipaddr": "10.10.1.2",
          "loginLocation": "江西省吉安市",
          "browser": "Edge",
          "os": "Windows",
          "user": {
            "@type": "com.ruoyi.common.core.domain.entity.SysUser",
            "userName": "admin",
            "status": "0",
            "delFlag": "0",
            "dept": {
              "@type": "com.ruoyi.system.domain.SysDept",
              "deptName": "吉安管理中心"
            }
          }
        }
        """;

        var valid = RuoYiOnlineSessionReader.TryRead(json, Uuid, now, out var session);

        Assert.That(valid, Is.True);
        Assert.That(session!.TokenId, Is.EqualTo(Uuid));
        Assert.That(session.SessionId, Is.EqualTo("session-abc"));
        Assert.That(session.UserName, Is.EqualTo("admin"));
        Assert.That(session.DeptName, Is.EqualTo("吉安管理中心"));
        Assert.That(session.LoginTime, Is.EqualTo(now.ToUnixTimeMilliseconds()));
    }

    /// <summary>验证无效 UUID、过期会话和禁用用户被剔除。</summary>
    [Test]
    public void TryRead_RejectsExpiredOrDisabledSessions()
    {
        var now = DateTimeOffset.UtcNow;
        var expired = CreateJson(now.AddMinutes(-1).ToUnixTimeMilliseconds(), "0");
        var disabled = CreateJson(now.AddMinutes(30).ToUnixTimeMilliseconds(), "1");

        Assert.That(RuoYiOnlineSessionReader.TryRead(expired, Uuid, now, out _), Is.False);
        Assert.That(RuoYiOnlineSessionReader.TryRead(disabled, Uuid, now, out _), Is.False);
        Assert.That(RuoYiOnlineSessionReader.TryRead(CreateJson(now.AddMinutes(30).ToUnixTimeMilliseconds(), "0"),
            "bad-id", now, out _), Is.False);
    }

    private static string CreateJson(long expireTime, string status) =>
        $$"""
        {
          "token": "{{Uuid}}",
          "loginTime": 1764000000000,
          "expireTime": {{expireTime}},
          "ipaddr": "127.0.0.1",
          "browser": "Chrome",
          "os": "Linux",
          "user": {"userName":"operator","status":"{{status}}","delFlag":"0"}
        }
        """;
}
