/*
 * @description 生成 Java /captchaImage 所需的图片并保存两分钟 Redis 答案。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.Security;

/// <summary>负责创建验证码题面、JPEG 图片和 Java 兼容 Redis 答案。</summary>
/// <param name="loginState">Java captcha_codes Redis key 的读写端口。</param>
/// <param name="options">math/char 验证码类型配置。</param>
public sealed class RuoYiCaptchaService(
    IRuoYiLoginStateStore loginState,
    IOptions<RuoYiCaptchaOptions> options)
{
    /// <summary>验证码有效期，等价于 Java Constants.CAPTCHA_EXPIRATION。</summary>
    public static readonly TimeSpan CaptchaLifetime = TimeSpan.FromMinutes(2);

    /// <summary>生成 JPEG Base64 图片并设置一次性 Redis answer。</summary>
    /// <param name="cancellationToken">Redis 操作取消信号。</param>
    /// <returns>验证码 UUID 和无 data URI 前缀的 Base64 JPEG。</returns>
    /// <remarks>每次调用生成新 UUID；Redis 采用 NX 写入，避免意外覆盖仍有效的验证码。</remarks>
    public async Task<RuoYiCaptchaImage> GenerateAsync(CancellationToken cancellationToken = default)
    {
        var mathStyle = string.Equals(options.Value.CaptchaType, "math", StringComparison.Ordinal);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var challenge = mathStyle
                ? RuoYiCaptchaGenerator.CreateMath()
                : RuoYiCaptchaGenerator.CreateCharacters();
            var jpeg = RuoYiCaptchaRenderer.RenderJpeg(challenge.DisplayText, mathStyle);
            var uuid = Guid.NewGuid().ToString("N");
            var saved = await loginState.CreateCaptchaAsync(
                uuid, challenge.Answer, CaptchaLifetime, cancellationToken).ConfigureAwait(false);
            if (saved)
            {
                return new RuoYiCaptchaImage(uuid, Convert.ToBase64String(jpeg));
            }
        }

        throw new InvalidOperationException("无法创建唯一的验证码 Redis 键，请重试。");
    }
}
