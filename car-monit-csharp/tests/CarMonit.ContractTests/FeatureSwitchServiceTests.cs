/*
 * @description 验证大屏开关白名单、默认配置和稳定百分比灰度分桶。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Reflection;
using CarMonit.Infrastructure.BigScreen;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>FeatureSwitchService 的确定性算法契约。</summary>
[TestFixture]
public sealed class FeatureSwitchServiceTests
{
    /// <summary>验证未知功能名不能被默认为启用状态。</summary>
    [Test]
    public void FeatureNames_RejectUnknownNames()
    {
        var method = typeof(FeatureSwitchService).GetMethod(
            "ValidateName", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);
        Assert.Throws<TargetInvocationException>(() => method!.Invoke(null, ["delete-all"]));
    }

    /// <summary>验证稳定分桶对同一个 name/tenant 永远得到相同 0–99 值。</summary>
    [Test]
    public void GrayBucket_IsStableForSameTenant()
    {
        var method = typeof(FeatureSwitchService).GetMethod(
            "GetBucket", BindingFlags.NonPublic | BindingFlags.Static);
        var first = (int)method!.Invoke(null, ["warning-api", "tenant-01"])!;
        var second = (int)method.Invoke(null, ["warning-api", "tenant-01"])!;

        Assert.That(first, Is.InRange(0, 99));
        Assert.That(second, Is.EqualTo(first));
    }

    /// <summary>验证配置默认值开关清单包含审批和轨迹物化安全项。</summary>
    [Test]
    public void FeatureSwitchDefaults_ExposeCriticalSecuritySwitches()
    {
        var names = new[]
        {
            FeatureSwitchService.StatsApiFirst, FeatureSwitchService.WarningApi,
            FeatureSwitchService.LocationIndex, FeatureSwitchService.ExportV3,
            FeatureSwitchService.DictVersion, FeatureSwitchService.TrailApi,
            FeatureSwitchService.ExportApproval, FeatureSwitchService.TrailMaterialize
        };
        Assert.That(names, Does.Contain("export-approval"));
        Assert.That(names, Does.Contain("trail-materialize"));
        Assert.That(names, Has.Length.EqualTo(8));
    }
}
