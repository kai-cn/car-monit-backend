/*
 * @description 验证 Java math/char 验证码规则及跨平台 JPEG 输出。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Infrastructure.Security;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证码规则和图片编码契约测试。</summary>
[TestFixture]
public sealed class RuoYiCaptchaTests
{
    /// <summary>数学题只生成 0..9 操作数，题面不暴露答案且答案非负。</summary>
    [Test]
    public void MathCaptcha_HidesAnswerAndProducesNonNegativeInteger()
    {
        for (var index = 0; index < 100; index++)
        {
            var challenge = RuoYiCaptchaGenerator.CreateMath(new Random(index));
            Assert.That(challenge.DisplayText, Does.EndWith("=?"));
            Assert.That(int.TryParse(challenge.Answer, out var answer), Is.True);
            Assert.That(answer, Is.GreaterThanOrEqualTo(0));
            Assert.That(challenge.DisplayText, Does.Match("^[0-9]+[+*/-][0-9]+=\\?$"));
        }
    }

    /// <summary>字符验证码使用 Java Kaptcha 默认字母表并生成四位答案。</summary>
    [Test]
    public void CharacterCaptcha_UsesJavaDefaultAlphabet()
    {
        const string alphabet = "abcde2345678gfynmnpwx";
        var challenge = RuoYiCaptchaGenerator.CreateCharacters(new Random(7));

        Assert.That(challenge.Answer, Has.Length.EqualTo(4));
        Assert.That(challenge.DisplayText, Is.EqualTo(challenge.Answer));
        Assert.That(challenge.Answer.All(alphabet.Contains), Is.True);
    }

    /// <summary>验证码渲染输出 160x60 JPEG，可由 ImageSharp 解码且有正确文件签名。</summary>
    [Test]
    public void Renderer_ProducesReadableJpegWithExpectedDimensions()
    {
        var bytes = RuoYiCaptchaRenderer.RenderJpeg("3*4=?");

        Assert.That(bytes.Length, Is.GreaterThan(500));
        Assert.That(bytes[0], Is.EqualTo(0xFF));
        Assert.That(bytes[1], Is.EqualTo(0xD8));

        using var image = Image.Load<Rgba32>(bytes);
        Assert.That(image.Width, Is.EqualTo(160));
        Assert.That(image.Height, Is.EqualTo(60));
    }
}
