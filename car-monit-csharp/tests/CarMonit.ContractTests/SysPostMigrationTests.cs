/*
 * @description 验证 SysPostMapper 动态查询的筛选语义与 SQL 参数边界。
 * @author GPT-6
 * @date 2026-11-29 20:45:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>岗位管理迁移契约测试。</summary>
[TestFixture]
public sealed class SysPostMigrationTests
{
    /// <summary>岗位编码和名称采用包含匹配，状态采用等值匹配。</summary>
    [Test]
    public void SqlBuilder_UsesJavaLikeAndExactStatusSemantics()
    {
        var parts = SysPostSqlBuilder.BuildWhere(new SysPostQuery
        {
            PostCode = "leader",
            PostName = "部门",
            Status = "0"
        });

        Assert.That(parts.WhereClause, Does.Contain("post_code LIKE CONCAT('%', @postCode, '%')"));
        Assert.That(parts.WhereClause, Does.Contain("post_name LIKE CONCAT('%', @postName, '%')"));
        Assert.That(parts.WhereClause, Does.Contain("status = @status"));
        Assert.That(parts.Parameters["@postCode"], Is.EqualTo("leader"));
        Assert.That(parts.Parameters["@postName"], Is.EqualTo("部门"));
        Assert.That(parts.Parameters["@status"], Is.EqualTo("0"));
    }

    /// <summary>调用方输入只进入参数集合，不会拼接进 SQL 文本。</summary>
    [Test]
    public void SqlBuilder_DoesNotInterpolateUntrustedSearchText()
    {
        const string input = "x' OR 1=1 --";
        var parts = SysPostSqlBuilder.BuildWhere(new SysPostQuery { PostName = input });

        Assert.That(parts.WhereClause, Does.Contain("@postName"));
        Assert.That(parts.WhereClause, Does.Not.Contain(input));
        Assert.That(parts.Parameters["@postName"], Is.EqualTo(input));
    }

    /// <summary>未提供筛选项时不产生多余 WHERE 或空条件。</summary>
    [Test]
    public void SqlBuilder_EmptyQueryProducesNoWhereClause()
    {
        var parts = SysPostSqlBuilder.BuildWhere(new SysPostQuery());

        Assert.That(parts.WhereClause, Is.Empty);
        Assert.That(parts.Parameters, Is.Empty);
    }
}
