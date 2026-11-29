/*
 * @description 定义 SysDictTypeMapper.selectDictTypeList 的过滤查询条件。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Configuration;

/// <summary>字典类型列表筛选项。</summary>
public sealed class SysDictTypeQuery
{
    /// <summary>按字典名称模糊检索。</summary>
    public string? DictName { get; set; }
    /// <summary>按字典类型模糊检索。</summary>
    public string? DictType { get; set; }
    /// <summary>按启停状态精确检索。</summary>
    public string? Status { get; set; }
    /// <summary>创建日期起始边界。</summary>
    public DateTime? BeginTime { get; set; }
    /// <summary>创建日期结束边界。</summary>
    public DateTime? EndTime { get; set; }
}
