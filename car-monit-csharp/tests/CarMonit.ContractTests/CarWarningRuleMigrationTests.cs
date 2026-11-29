using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;
using CarMonit.Infrastructure.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证预警规则 Mapper 筛选与 Java Redis 规则投影契约。</summary>
[TestFixture]
public sealed class CarWarningRuleMigrationTests
{
    /// <summary>验证规则列表始终排除逻辑删除行并保留 Java LIKE/精确匹配字段。</summary>
    [Test]
    public void QueryBuilder_PreservesLegacyRuleFilters()
    {
        var parts = CarWarningRuleSqlBuilder.Build(new CarWarningRuleQuery
        {
            RuleName = "重点车辆",
            NoticeRangeId = "S01,S02",
            NoticeRangeAnme = "吉安",
            NoticeUserId = "1001,1002",
            NoticeUserName = "管理员",
            OrgName = "管理中心",
            ApplyTime1 = "2026-01-01",
            ApplyTime2 = "2026-01-31"
        });

        Assert.That(parts.WhereSql, Does.Contain("t.del_flag = '0'"));
        Assert.That(parts.WhereSql, Does.Contain("t.rule_name LIKE CONCAT('%', @ruleName, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("t.notice_range_id = @noticeRangeId"));
        Assert.That(parts.WhereSql, Does.Contain("t.notice_range_anme LIKE CONCAT('%', @noticeRangeAnme, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("t.notice_user_id = @noticeUserId"));
        Assert.That(parts.WhereSql, Does.Contain("t.notice_user_name LIKE CONCAT('%', @noticeUserName, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("STR_TO_DATE(@applyTime1"));
        Assert.That(parts.WhereSql, Does.Contain("DATE_ADD(STR_TO_DATE(@applyTime2"));
        Assert.That(parts.WhereSql, Does.Not.Contain("吉安"));
        Assert.That(parts.Parameters["@noticeRangeId"], Is.EqualTo("S01,S02"));
    }

    /// <summary>验证一个用户/通知方式下多个规则范围合并至 Java 格式 key。</summary>
    [Test]
    public void CacheProjection_GroupsNoticeRangesByUserAndType()
    {
        var rules = new[]
        {
            new CarWarningRule
            {
                NoticeUserId = "1001,1002,",
                NoticeRangeId = "S01,S02,",
                NoticeType = "sms"
            },
            new CarWarningRule
            {
                NoticeUserId = "1001",
                NoticeRangeId = "S03",
                NoticeType = "sms"
            },
            new CarWarningRule
            {
                NoticeUserId = "1001",
                NoticeRangeId = "G01",
                NoticeType = "wechat"
            }
        };

        var projection = CarWarningRuleCacheProjection.Build(rules);

        Assert.That(projection["car_warning_rule:1001typesms"], Is.EqualTo(new[] { "S01", "S02", "S03" }));
        Assert.That(projection["car_warning_rule:1002typesms"], Is.EqualTo(new[] { "S01", "S02" }));
        Assert.That(projection["car_warning_rule:1001typewechat"], Is.EqualTo(new[] { "G01" }));
    }
}
