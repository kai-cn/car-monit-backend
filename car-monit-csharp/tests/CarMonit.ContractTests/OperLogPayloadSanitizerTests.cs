/*
 * @description 验证操作日志数据快照删除密码、验证码、token 并限制响应体长度。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Api.Filters;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>操作日志快照脱敏契约。</summary>
[TestFixture]
public sealed class OperLogPayloadSanitizerTests
{
    /// <summary>验证请求快照强制排除密码、验证码、token 和自定义敏感字段。</summary>
    [Test]
    public void SanitizeArguments_RemovesSensitiveRequestKeys()
    {
        var safe = OperLogPayloadSanitizer.SanitizeArguments(new Dictionary<string, object?>
        {
            ["username"] = "admin",
            ["password"] = "plaintext-secret",
            ["confirmPassword"] = "plaintext-secret",
            ["uuid"] = "captcha-uuid",
            ["token"] = "jwt-token",
            ["remark"] = "safe"
        }, ["remark"]);

        Assert.That(safe, Does.Contain("admin"));
        Assert.That(safe, Does.Not.Contain("plaintext-secret"));
        Assert.That(safe, Does.Not.Contain("captcha-uuid"));
        Assert.That(safe, Does.Not.Contain("jwt-token"));
        Assert.That(safe, Does.Not.Contain("safe"));
    }

    /// <summary>验证嵌套响应的 password 和 token 字段被递归清除。</summary>
    [Test]
    public void SanitizeResponse_RemovesNestedSecretProperties()
    {
        var safe = OperLogPayloadSanitizer.SanitizeResponse(new
        {
            code = 200,
            data = new { userName = "admin", password = "hashed", token = "jwt", visible = "ok" }
        });

        Assert.That(safe, Does.Contain("admin"));
        Assert.That(safe, Does.Contain("ok"));
        Assert.That(safe, Does.Not.Contain("hashed"));
        Assert.That(safe, Does.Not.Contain("jwt"));
    }

    /// <summary>验证长响应快照被限制为 2000 字符。</summary>
    [Test]
    public void SanitizeResponse_TruncatesToTwoThousandCharacters()
    {
        var safe = OperLogPayloadSanitizer.SanitizeResponse(new { data = new string('x', 5000) });
        Assert.That(safe.Length, Is.LessThanOrEqualTo(2000));
    }
}
