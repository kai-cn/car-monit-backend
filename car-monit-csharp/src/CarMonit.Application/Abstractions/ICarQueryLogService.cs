using CarMonit.Application.Configuration;
using CarMonit.Domain.Audit;

namespace CarMonit.Application.Abstractions;

/// <summary>定义查询审计记录维护及供业务查询入口调用的记录用例。</summary>
public interface ICarQueryLogService
{
    /// <summary>按条件查询有效审计记录。</summary>
    Task<IReadOnlyList<CarQueryLog>> QueryAsync(CarQueryLogQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询有效审计记录。</summary>
    Task<(IReadOnlyList<CarQueryLog> Rows, long Total)> QueryPageAsync(CarQueryLogQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按主键读取审计记录，包含逻辑删除行。</summary>
    Task<CarQueryLog?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>保存审计记录。</summary>
    Task<string> SaveAsync(CarQueryLog item, long actorUserId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>由业务查询接口记录一次查看/导出行为。</summary>
    /// <param name="queryCondition">业务筛选条件序列化文本，不得包含认证凭据。</param>
    /// <param name="modelType">模块类型编码。</param>
    /// <param name="menuPoint">功能类型编码。</param>
    /// <param name="userId">认证会话中的用户 ID。</param>
    /// <param name="userName">认证会话中的用户显示名称。</param>
    /// <param name="userIp">由服务端连接上下文获取的客户端 IP。</param>
    /// <param name="epsId">用户所属单位。</param>
    /// <param name="tenantId">用户租户。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    Task RecordAsync(string queryCondition, string modelType, string menuPoint, long userId,
        string? userName, string? userIp, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量软删除审计记录。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
