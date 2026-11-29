/*
 * @description 验证 Java math/char 验证码规则及 BCL PNG 输出。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Buffers.Binary;
using System.IO.Compression;
using CarMonit.Infrastructure.Security;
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

    /// <summary>验证码渲染输出标准 160x60 PNG 并以 ZLib 压缩扫描行。</summary>
    [Test]
    public void Renderer_ProducesValidPngWithExpectedDimensions()
    {
        var bytes = RuoYiCaptchaRenderer.RenderPng("3*4=?");

        Assert.That(bytes.Length, Is.GreaterThan(100));
        Assert.That(bytes.Take(8), Is.EqualTo(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
        Assert.That(BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4)), Is.EqualTo(160));
        Assert.That(BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4)), Is.EqualTo(60));

        var idatOffset = 8 + 25;
        Assert.That(System.Text.Encoding.ASCII.GetString(bytes, idatOffset + 4, 4), Is.EqualTo("IDAT"));
        var idatLength = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(idatOffset, 4));
        using var compressed = new MemoryStream(bytes, idatOffset + 8, idatLength);
        using var zlib = new ZLibStream(compressed, CompressionMode.Decompress);
        using var raw = new MemoryStream();
        zlib.CopyTo(raw);
        Assert.That(raw.Length, Is.EqualTo(60 * (1 + 160 * 3)));
    }
}
