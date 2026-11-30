/*
 * @description 验证导出下载 HMAC 票据与任务、用户和时效绑定。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Infrastructure.BigScreen;
using CarMonit.Infrastructure.Security;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>导出下载令牌的安全契约。</summary>
[TestFixture]
public sealed class ExportDownloadTokenServiceTests
{
    /// <summary>验证同一任务/用户可验签，换用户或 taskId 都不能复用。</summary>
    [Test]
    public void DownloadToken_BindsTaskAndUser()
    {
        var service = new ExportDownloadTokenService(Options.Create(new ExportOrchestrationOptions
        {
            SigningSecret = "0123456789abcdef0123456789abcdef",
            DownloadTokenTtlSeconds = 900
        }));
        var token = service.Sign("exp-100", "100");

        Assert.That(service.Verify(token, "exp-100", "100"), Is.True);
        Assert.That(service.Verify(token, "exp-100", "101"), Is.False);
        Assert.That(service.Verify(token, "exp-101", "100"), Is.False);
        Assert.That(service.Verify(token + "x", "exp-100", "100"), Is.False);
    }

    /// <summary>验证配置密钥短于 32 字节时拒绝签发而不是使用弱默认密钥。</summary>
    [Test]
    public void DownloadToken_RejectsWeakSigningSecret()
    {
        var service = new ExportDownloadTokenService(Options.Create(new ExportOrchestrationOptions
        {
            SigningSecret = "short-secret"
        }));

        Assert.Throws<InvalidOperationException>(() => service.Sign("exp-100", "100"));
    }
}
