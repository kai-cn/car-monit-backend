/*
 * @description 验证 SysUpgradeInfoMapper 的精确筛选、软删除标志和会话权限边界。
 * @author GPT-6
 * @date 2026-11-29 23:40:00
 */
using System.Reflection;
using CarMonit.Api.Controllers;
using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>系统升级记录迁移契约测试。</summary>
[TestFixture]
public sealed class SysUpgradeInfoMigrationTests
{
    /// <summary>SQL 保留 Java 精确筛选字段和有效记录条件，筛选值都放入参数。</summary>
    [Test]
    public void SqlBuilder_PreservesJavaExactFiltersAndSoftDelete()
    {
        const string maliciousInfo = "升级' OR 1=1 --";
        var parts = SysUpgradeInfoSqlBuilder.BuildWhere(new SysUpgradeInfoQuery
        {
            Id = "3c0c0c0c0c0c0c0c0c0c0c0c0c0c0c0c", Ver = "v2.3.1",
            Info = maliciousInfo, BackCol1 = "1", EpsId = 10, TenantId = 20, CreateBy = 100
        });
        Assert.That(parts.WhereClause, Does.Contain("t.del_flag='0'"));
        Assert.That(parts.WhereClause, Does.Contain("t.id=@id"));
        Assert.That(parts.WhereClause, Does.Contain("t.ver=@ver"));
        Assert.That(parts.WhereClause, Does.Contain("t.info=@info"));
        Assert.That(parts.WhereClause, Does.Contain("t.back_col1=@backCol1"));
        Assert.That(parts.WhereClause, Does.Contain("t.eps_id=@epsId"));
        Assert.That(parts.WhereClause, Does.Contain("t.tenant_id=@tenantId"));
        Assert.That(parts.WhereClause, Does.Contain("t.create_by=@createBy"));
        Assert.That(parts.WhereClause, Does.Not.Contain(maliciousInfo));
        Assert.That(parts.Parameters["@info"], Is.EqualTo(maliciousInfo));
    }

    /// <summary>Controller 所有路由需要登录，不能作为匿名接口访问升级记录。</summary>
    [Test]
    public void Controller_RequiresAuthentication()
    {
        Assert.That(typeof(SysUpgradeInfoController).GetCustomAttribute<AuthorizeAttribute>(), Is.Not.Null);
        Assert.That(typeof(SysUpgradeInfoController).GetMethod(nameof(SysUpgradeInfoController.Newest))!
            .GetCustomAttribute<AllowAnonymousAttribute>(), Is.Null);
    }

    /// <summary>查询/写入路由保留 Java GET/POST/PUT 语义。</summary>
    [Test]
    public void Controller_UsesExpectedHttpMethods()
    {
        var type = typeof(SysUpgradeInfoController);
        Assert.That(type.GetMethod(nameof(SysUpgradeInfoController.List))!.GetCustomAttributes(typeof(HttpGetAttribute), true), Is.Not.Empty);
        Assert.That(type.GetMethod(nameof(SysUpgradeInfoController.Add))!.GetCustomAttributes(typeof(HttpPostAttribute), true), Is.Not.Empty);
        Assert.That(type.GetMethod(nameof(SysUpgradeInfoController.Edit))!.GetCustomAttributes(typeof(HttpPutAttribute), true), Is.Not.Empty);
    }
}
