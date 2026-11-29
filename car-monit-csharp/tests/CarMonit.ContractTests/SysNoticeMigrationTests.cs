/*
 * @description 验证 SysNoticeMapper 查询条件、公告匿名查看边界和菜单权限。
 * @author GPT-6
 * @date 2026-11-29 22:30:00
 */
using System.Reflection;
using CarMonit.Api.Controllers;
using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>系统通知公告迁移契约测试。</summary>
[TestFixture]
public sealed class SysNoticeMigrationTests
{
    /// <summary>标题和业务名采用包含匹配，其他过滤器保持 Java 精确匹配。</summary>
    [Test]
    public void SqlBuilder_MatchesJavaNoticeFilterSemantics()
    {
        var parts = SysNoticeSqlBuilder.BuildWhere(new SysNoticeQuery
        {
            NoticeTitle = "道路", NoticeType = "1", CreateBy = "100",
            Status = "0", BussId = "42", BussName = "收费站",
            TenantId = 200, NoticeContent = "车辆异常"
        });
        Assert.That(parts.WhereClause, Does.Contain("t.notice_title LIKE CONCAT('%', @noticeTitle, '%')"));
        Assert.That(parts.WhereClause, Does.Contain("t.notice_type = @noticeType"));
        Assert.That(parts.WhereClause, Does.Contain("t.create_by = @createBy"));
        Assert.That(parts.WhereClause, Does.Contain("t.status = @status"));
        Assert.That(parts.WhereClause, Does.Contain("t.buss_id = @bussId"));
        Assert.That(parts.WhereClause, Does.Contain("t.buss_name LIKE CONCAT('%', @bussName, '%')"));
        Assert.That(parts.WhereClause, Does.Contain("(t.tenant_id = @tenantId OR t.tenant_id = 100)"));
        Assert.That(parts.WhereClause, Does.Contain("t.notice_content = @noticeContent"));
        Assert.That(parts.Parameters["@tenantId"], Is.EqualTo(200L));
    }

    /// <summary>恶意筛选字符串只能进入参数集合，不能改写 SQL 结构。</summary>
    [Test]
    public void SqlBuilder_DoesNotInterpolateUntrustedInput()
    {
        const string payload = "' OR 1=1 --";
        var parts = SysNoticeSqlBuilder.BuildWhere(new SysNoticeQuery { NoticeTitle = payload });
        Assert.That(parts.WhereClause, Does.Not.Contain(payload));
        Assert.That(parts.Parameters["@noticeTitle"], Is.EqualTo(payload));
    }

    /// <summary>公开匿名范围严格限制在 Java 指定的 /view/{noticeId} 路由。</summary>
    [Test]
    public void AnonymousView_IsExplicitlyAllowedButOtherReadRoutesRequireAuthentication()
    {
        var view = typeof(SysNoticeController).GetMethod(nameof(SysNoticeController.View))!;
        var getInfo = typeof(SysNoticeController).GetMethod(nameof(SysNoticeController.GetInfo))!;
        Assert.That(view.GetCustomAttribute<AllowAnonymousAttribute>(), Is.Not.Null);
        Assert.That(getInfo.GetCustomAttribute<AuthorizeAttribute>(), Is.Not.Null);
        Assert.That(typeof(SysNoticeController).GetMethod(nameof(SysNoticeController.List))!
            .GetCustomAttribute<AuthorizeAttribute>(), Is.Not.Null);
    }

    /// <summary>公告增改删接口沿用 Java system:notice 权限标识。</summary>
    [TestCase(nameof(SysNoticeController.Add), "perm:system:notice:add")]
    [TestCase(nameof(SysNoticeController.Edit), "perm:system:notice:edit")]
    [TestCase(nameof(SysNoticeController.Remove), "perm:system:notice:remove")]
    public void MutationEndpoints_RequireJavaPermissions(string methodName, string policy)
    {
        var method = typeof(SysNoticeController).GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public)!;
        Assert.That(method.GetCustomAttribute<AuthorizeAttribute>()?.Policy, Is.EqualTo(policy));
    }
}
