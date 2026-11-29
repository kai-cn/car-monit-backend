/*
 * @description 定义异常流水保存成功、区间冲突和更新目标缺失结果。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>异常流水保存状态。</summary>
public enum CarExceptRecordSaveStatus
{
    /// <summary>新增或更新成功。</summary>
    Saved = 0,
    /// <summary>同车牌已有有效记录且时间区间重叠。</summary>
    TimeOverlap = 1,
    /// <summary>更新目标不存在或已经软删除。</summary>
    NotFound = 2
}

/// <summary>异常流水保存操作结果。</summary>
/// <param name="Status">保存状态。</param>
/// <param name="Id">新增或更新的异常流水 ID。</param>
public sealed record CarExceptRecordSaveResult(CarExceptRecordSaveStatus Status, string Id);