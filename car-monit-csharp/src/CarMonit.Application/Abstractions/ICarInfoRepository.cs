using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义车辆档案的关系型持久化边界。</summary>
public interface ICarInfoRepository
{
    /// <summary>按 Java CarInfoMapper 的筛选规则读取车辆档案。</summary>
    /// <param name="query">车辆字段筛选条件；空字段不参与过滤。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>逻辑删除过滤后的车辆记录，按创建时间倒序排列。</returns>
    Task<IReadOnlyList<CarInfo>> QueryAsync(CarInfo query, CancellationToken cancellationToken = default);

    /// <summary>分页读取车辆档案及完整匹配总数。</summary>
    /// <param name="query">车辆字段筛选条件。</param>
    /// <param name="pageNum">从 1 开始的页码。</param>
    /// <param name="pageSize">页容量，最大 200。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>当前页与未分页的匹配总数。</returns>
    Task<(IReadOnlyList<CarInfo> Rows, long Total)> QueryPageAsync(
        CarInfo query, int pageNum, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>读取车辆详情，额外包含轨迹 JSON。</summary>
    /// <param name="id">车辆主键。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>逻辑删除车辆不返回；未找到时为 null。</returns>
    Task<CarInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>在串行化事务中执行车牌重复检查和新增/修改。</summary>
    /// <param name="item">车辆档案请求。</param>
    /// <param name="userId">当前登录用户 ID。</param>
    /// <param name="epsId">当前用户所属单位 ID。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>包含结果类型和实际车辆 ID 的保存结果。</returns>
    /// <remarks>car_no 只有普通索引，没有唯一约束；Serializable 锁定读降低并发重复写入风险，但不能替代数据库唯一约束。</remarks>
    Task<CarInfoSaveResult> SaveAsync(
        CarInfo item, long userId, long? epsId, CancellationToken cancellationToken = default);

    /// <summary>按 ID 集合执行逻辑删除。</summary>
    /// <param name="ids">车辆主键集合。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>实际更新为 del_flag=1 的记录数。</returns>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}

/// <summary>车辆档案新增/修改结果。</summary>
public sealed record CarInfoSaveResult(CarInfoSaveStatus Status, string? Id);

/// <summary>车辆档案保存状态。</summary>
public enum CarInfoSaveStatus
{
    /// <summary>新增或修改成功。</summary>
    Saved,
    /// <summary>车牌号已被其他未删除车辆使用。</summary>
    DuplicatePlate,
    /// <summary>待修改车辆不存在或已被逻辑删除。</summary>
    NotFound
}
