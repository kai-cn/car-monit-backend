using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义车辆档案查询和维护用例。</summary>
public interface ICarInfoService
{
    /// <summary>按条件查询车辆档案。</summary>
    Task<IReadOnlyList<CarInfo>> QueryAsync(CarInfo query, CancellationToken cancellationToken = default);

    /// <summary>分页查询车辆档案。</summary>
    Task<(IReadOnlyList<CarInfo> Rows, long Total)> QueryPageAsync(
        CarInfo query, int pageNum, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>按车辆主键读取档案详情。</summary>
    Task<CarInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>保存车辆档案；根据 Id 是否为空选择新增或修改。</summary>
    /// <param name="item">车辆请求数据，车牌号必填；空白字符会在保存前清理。</param>
    /// <param name="userId">由认证会话解析出的当前用户 ID。</param>
    /// <param name="epsId">由认证会话解析出的创建单位 ID。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>重复车牌、记录不存在或成功保存的结构化结果。</returns>
    Task<CarInfoSaveResult> SaveAsync(CarInfo item, long userId, long? epsId, CancellationToken cancellationToken = default);

    /// <summary>按 ID 集合逻辑删除车辆档案。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
