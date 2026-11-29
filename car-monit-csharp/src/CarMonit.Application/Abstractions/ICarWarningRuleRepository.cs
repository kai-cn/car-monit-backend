using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;

namespace CarMonit.Application.Abstractions;

/// <summary>定义预警通知规则的 MySQL 持久化边界。</summary>
public interface ICarWarningRuleRepository
{
    /// <summary>按 Java Mapper 字段条件查询有效规则。</summary>
    Task<IReadOnlyList<CarWarningRule>> QueryAsync(
        CarWarningRuleQuery query, CancellationToken cancellationToken = default);

    /// <summary>分页查询规则及总数。</summary>
    Task<(IReadOnlyList<CarWarningRule> Rows, long Total)> QueryPageAsync(
        CarWarningRuleQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>读取规则详情；为兼容 Java selectCarWarningRuleById，不额外排除软删除行。</summary>
    Task<CarWarningRule?> FindByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>事务式新增或修改通知规则。</summary>
    /// <param name="item">预警规则。</param>
    /// <param name="userId">由已验证登录会话获取的用户 ID。</param>
    /// <param name="epsId">当前用户单位 ID。</param>
    /// <param name="tenantId">当前用户租户 ID。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>保存后的规则 ID。</returns>
    Task<string> SaveAsync(
        CarWarningRule item, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default);

    /// <summary>将多个规则标记为 del_flag=1。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
