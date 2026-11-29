using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;

namespace CarMonit.Application.Abstractions;

/// <summary>定义预警规则 CRUD 和 Java Redis 投影重建用例。</summary>
public interface ICarWarningRuleService
{
    /// <summary>按筛选条件读取当前有效规则。</summary>
    Task<IReadOnlyList<CarWarningRule>> QueryAsync(CarWarningRuleQuery query, CancellationToken cancellationToken = default);

    /// <summary>分页读取当前有效规则。</summary>
    Task<(IReadOnlyList<CarWarningRule> Rows, long Total)> QueryPageAsync(
        CarWarningRuleQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>按主键读取规则详情。</summary>
    Task<CarWarningRule?> FindByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>保存规则并在 MySQL 提交后重建 API 消费的 Redis 通知范围投影。</summary>
    Task<string> SaveAsync(
        CarWarningRule item, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default);

    /// <summary>软删除规则并重建 Redis 通知范围投影。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
