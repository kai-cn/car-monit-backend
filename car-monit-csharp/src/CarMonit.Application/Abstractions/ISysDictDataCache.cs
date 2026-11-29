/*
 * @description 定义 Java sys_dict:{dictType} 字典列表缓存端口。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>跨 Java/C# 进程复用的字典列表缓存。</summary>
public interface ISysDictDataCache
{
    /// <summary>读取字典列表；缓存未命中时返回 null。</summary>
    Task<IReadOnlyList<SysDictData>?> GetAsync(string key, CancellationToken cancellationToken = default);
    /// <summary>写入 Java 兼容 JSON 字典列表。</summary>
    Task SetAsync(string key, IReadOnlyList<SysDictData> values, CancellationToken cancellationToken = default);
    /// <summary>删除已知类型的字典缓存 key。</summary>
    Task RemoveManyAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken = default);
}
