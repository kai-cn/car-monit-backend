namespace CarMonit.Application.Abstractions;

/// <summary>定义 Java car_warning_rule:* 订阅范围 Redis 投影读写。</summary>
public interface ICarWarningRuleCache
{
    /// <summary>以数据库规则完整快照替换旧版预警范围 Redis 键集合。</summary>
    /// <param name="rules">key 为 car_warning_rule:{userId}type{noticeType}，value 为通知范围 ID 有序列表。</param>
    /// <param name="cancellationToken">缓存操作取消信号。</param>
    /// <remarks>目标键使用 Java 原始 key 前缀且不设置 TTL；先写当前键后删除过期键。</remarks>
    Task ReplaceAsync(IReadOnlyDictionary<string, IReadOnlyList<string>> rules, CancellationToken cancellationToken = default);

    /// <summary>读取指定用户和通知类型对应的预警范围 ID。</summary>
    /// <param name="userId">当前已认证用户 ID。</param>
    /// <param name="noticeType">通知方式编码，例如 1。</param>
    /// <param name="cancellationToken">Redis 读取取消信号。</param>
    /// <returns>Redis 命中时返回范围 ID 列表；未配置、未命中或 Redis 不可用时返回空集合。</returns>
    Task<IReadOnlyList<string>> GetRangesAsync(long userId, string noticeType, CancellationToken cancellationToken = default);
}
