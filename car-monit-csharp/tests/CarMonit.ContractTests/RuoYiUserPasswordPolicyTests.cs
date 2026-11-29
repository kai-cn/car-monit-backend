/*
 * @description 验证 RuoYi 用户新增和重置密码的 Java 密码复杂度兼容规则。
 * @author GPT-6
 * @date 2026-11-29 20:50:00
 */
using CarMonit.Application.Security;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>Java CommonUtil.checkPassword 密码规则契约测试。</summary>
[TestFixture]
public sealed class RuoYiUserPasswordPolicyTests
{
    /// <summary>含大小写字母、数字和特殊字符，长度 8-20 的密码有效。</summary>
    [TestCase("Aa123456!")]
    [TestCase("A1b2C3d4@e5")]
    [TestCase("RoadUser2026#")]
    [TestCase("Aa12345 6!")]
    public void AcceptsPasswordWithAllFourCharacterClasses(string password) =>
        Assert.That(RuoYiUserPasswordPolicy.IsValid(password), Is.True);

    /// <summary>缺少任一字符类别、长度越界或包含 Java 正则不允许的下划线时密码无效。</summary>
    [TestCase("abcdefgh1!")]
    [TestCase("ABCDEFGH1!")]
    [TestCase("Abcdefgh!")]
    [TestCase("Abcdefg1")]
    [TestCase("Ab1!")]
    [TestCase("Aa12345678901234567890!")]
    [TestCase("Aa12345_6!")]
    [TestCase("")]
    [TestCase("   ")]
    public void RejectsPasswordOutsideJavaComplexityRule(string password) =>
        Assert.That(RuoYiUserPasswordPolicy.IsValid(password), Is.False);

    /// <summary>策略不 Trim 输入；Java 的非单词字符集合包含空格，因此该测试值仍符合原始规则。</summary>
    [Test]
    public void DoesNotNormalizePasswordBeforeValidation() =>
        Assert.That(RuoYiUserPasswordPolicy.IsValid(" Aa123456!"), Is.True,
            "Java \\W treats a space as a special character; do not trim or normalize it.");
}
