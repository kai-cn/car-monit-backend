/*
 * @description 配置 Java CaptchaController 使用的验证码类型。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Infrastructure.Security;

/// <summary>RuoYi 验证码选项。</summary>
public sealed class RuoYiCaptchaOptions
{
    /// <summary>对应 Java ruoyi.captchaType。</summary>
    public const string SectionName = "RuoYi";

    /// <summary>验证码类型，支持 math 数字计算或 char 字符。</summary>
    /// <value>默认沿用 Java application.yml 的 math。</value>
    public string CaptchaType { get; set; } = "math";
}

/// <summary>生成后供控制器返回的验证码图片。</summary>
/// <param name="Uuid">Redis 验证码键后缀。</param>
/// <param name="ImageBase64">JPEG 图片的 Base64，不带 data URI 前缀。</param>
public sealed record RuoYiCaptchaImage(string Uuid, string ImageBase64);
