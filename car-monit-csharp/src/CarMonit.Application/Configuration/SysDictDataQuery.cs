/*
 * @description 定义与 SysDictDataMapper.selectDictDataList 对应的筛选条件。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Configuration;

/// <summary>字典数据列表查询过滤项。</summary>
public sealed class SysDictDataQuery
{
    /// <summary>按字典类型精确过滤。</summary>
    public string? DictType { get; set; }
    /// <summary>按字典标签模糊检索。</summary>
    public string? DictLabel { get; set; }
    /// <summary>按状态精确过滤。</summary>
    public string? Status { get; set; }
}
