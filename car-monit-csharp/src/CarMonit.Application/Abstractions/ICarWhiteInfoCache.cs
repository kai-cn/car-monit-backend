using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义 Java white_car_list Redis 快照读写边界。</summary>
public interface ICarWhiteInfoCache
{
    /// <summary>读取 Java 共用的 white_car_list 整体白名单数组。</summary>
    /// <returns>不存在时返回 null。</returns>
    Task<IReadOnlyList<CarWhiteInfo>?> GetAsync(CancellationToken cancellationToken = default);
    /// <summary>替换 white_car_list 整体数组，不设置 TTL。</summary>
    /// <param name="items">MySQL 中当前有效的白名单档案。</param>
    /// <param name="cancellationToken">Redis 操作取消信号。</param>
    /// <remarks>保留 Java 类名 @type 元数据；需要真实 Fastjson2 consumer 集成验证。</remarks>
    Task SetAsync(IReadOnlyList<CarWhiteInfo> items, CancellationToken cancellationToken = default);
}
