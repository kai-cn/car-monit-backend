/*
 * @description 验证跨语言 Redis 键命名、JSON 协议与单值容量约束。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using CarMonit.Infrastructure.Redis;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证共享 Redis 的协议级约束。</summary>
[TestFixture]
public sealed class SharedRedisContractTests
{
    /// <summary>验证 Java/C#/Go 都能使用固定的 cm 环境域键名。</summary>
    [Test]
    public void SharedKey_UsesStableCrossServiceNamespace()
    {
        var key = SharedRedisKey.Create("cm", "prod", "dictionary", "section");

        Assert.That(key, Is.EqualTo("cm:prod:dictionary:section"));
    }

    /// <summary>验证键的各分段不能注入额外命名空间或空白字符。</summary>
    [Test]
    public void SharedKey_RejectsDelimiterAndWhitespaceInjection()
    {
        Assert.That(() => SharedRedisKey.Create("cm", "prod", "dictionary", "org:admin"),
            Throws.TypeOf<ArgumentException>());
        Assert.That(() => SharedRedisKey.Create("cm", "prod", "dictionary", "org admin"),
            Throws.TypeOf<ArgumentException>());
    }

    /// <summary>验证共享对象使用 camelCase JSON 字符串进行跨语言传输。</summary>
    [Test]
    public void SharedJsonSerializer_UsesCamelCaseAndRoundTrips()
    {
        var json = SharedRedisJsonSerializer.Serialize(new SharedSample { OrgCode = "030000011" }, 10240);
        Assert.That(json, Does.Contain("\"orgCode\":\"030000011\""));

        var value = SharedRedisJsonSerializer.Deserialize<SharedSample>(json);
        Assert.That(value?.OrgCode, Is.EqualTo("030000011"));
    }

    /// <summary>验证共享缓存值超过 10KB 时被拒绝，而不是生成 Redis 大键。</summary>
    [Test]
    public void SharedJsonSerializer_RejectsOversizedPayloads()
    {
        var value = new SharedSample { OrgCode = new string('x', 10240) };
        Assert.That(() => SharedRedisJsonSerializer.Serialize(value, 10240),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    private sealed class SharedSample
    {
        public string? OrgCode { get; init; }
    }
}
