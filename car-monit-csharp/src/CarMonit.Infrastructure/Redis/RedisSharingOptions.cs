/*
 * @description 统一配置跨服务 Redis 共享缓存的命名空间、逻辑库和 JSON 容量。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Infrastructure.Redis;

/// <summary>Redis 共享缓存配置。</summary>
public sealed class RedisSharingOptions
{
    /// <summary>配置节名称。</summary>
    public const string SectionName = "RedisSharing";

    /// <summary>是否启用共享 Redis。</summary>
    /// <value>本地默认 false；部署环境显式开启后才会建立 Redis 连接。</value>
    public bool Enabled { get; set; }

    /// <summary>Redis 连接字符串。</summary>
    /// <value>通过 Secret/环境变量注入；不允许提交真实密码。</value>
    public string ConnectionString { get; set; } = "";

    /// <summary>共享环境名。</summary>
    /// <value>例如 local/test/staging/prod，用于隔离不同环境的键空间。</value>
    public string Environment { get; set; } = "local";

    /// <summary>共享键前缀。</summary>
    /// <value>默认 cm；需与 API 服务的 Redis key 约定一致。</value>
    public string KeyPrefix { get; set; } = "cm";

    /// <summary>Redis 逻辑数据库索引。</summary>
    /// <value>默认 0，以对齐 Java backend 当前配置；部署时需确认 API 使用同一逻辑库。</value>
    public int Database { get; set; }

    /// <summary>允许缓存值的最大 UTF-8 字节数。</summary>
    /// <value>默认 10240 字节，遵守共享架构中的单 key 不超过 10KB 约束。</value>
    public int MaxSerializedValueBytes { get; set; } = 10_240;
}
