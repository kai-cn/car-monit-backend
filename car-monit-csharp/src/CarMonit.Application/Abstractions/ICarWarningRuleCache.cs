namespace CarMonit.Application.Abstractions;

/// <summary>定义 car-monit-api 使用的 Java 兼容预警规则 Redis 投影刷新。</summary>
public interface ICarWarningRuleCache
{
    /// <summary>以数据库规则完整快照替换 car_warning_rule:* Redis 投影。</summary>
    /// <param name="rules">Redis key 到通知范围 ID 有序列表的映射。</param>
    /// <param name="cancellationToken">缓存更新取消信号。</param>
    /// <returns>刷新完成的异步操作。</returns>
    /// <remarks>
    /// 目标键必须保留 Java 常量 car_warning_rule: 前缀，且无 TTL；不能改用 cm:{env} 通用键空间。
    /// Value 是 JSON 字符串数组，Java Fastjson 可按 List 兼容读取；需在真实 API Redis 环境完成集成互通验证。
    /// </remarks>
    Task ReplaceAsync(
        IReadOnlyDictionary<string, IReadOnlyList<string>> rules,
        CancellationToken cancellationToken = default);
}
