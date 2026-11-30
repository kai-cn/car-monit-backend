/*
 * @description 定义读取 Java 重点车辆 Redis car_list 快照的只读跨语言端口。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>读取由 backend 与 car-monit-api 共享的重点车辆 JSON 快照。</summary>
public interface ICarInfoSnapshotReader
{
    /// <summary>读取当前重点车辆快照。</summary>
    /// <param name="cancellationToken">Redis 读取取消信号。</param>
    /// <returns>Java Fastjson car_list 映射后的车辆档案；键不存在时返回 null。</returns>
    /// <exception cref="InvalidOperationException">Redis 未启用、JSON 格式不兼容或快照超过容量上限时抛出。</exception>
    Task<IReadOnlyList<CarInfo>?> GetCarListAsync(CancellationToken cancellationToken = default);
}
