/*
 * @description 定义 car_track_info 管理轨迹元数据的 Repository、Service 和 Excel 端口。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>轨迹管理记录仓储接口。</summary>
public interface ICarTrackInfoRepository
{
    /// <summary>按 Java Mapper 筛选条件查询有效轨迹管理记录。</summary>
    Task<IReadOnlyList<CarTrackInfo>> QueryAsync(CarTrackInfoQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询并返回总记录数。</summary>
    Task<(IReadOnlyList<CarTrackInfo> Rows, long Total)> QueryPageAsync(CarTrackInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>根据 ID 读取详情，包含轨迹 JSON 快照。</summary>
    Task<CarTrackInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>事务式新增/修改记录。</summary>
    Task<string> SaveAsync(CarTrackInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量逻辑删除。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}

/// <summary>车辆轨迹管理服务。</summary>
public interface ICarTrackInfoService
{
    /// <summary>按筛选条件查询有效轨迹管理记录。</summary>
    Task<IReadOnlyList<CarTrackInfo>> QueryAsync(CarTrackInfoQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询有效轨迹管理记录。</summary>
    Task<(IReadOnlyList<CarTrackInfo> Rows, long Total)> QueryPageAsync(CarTrackInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按主键读取详情，含轨迹 JSON 快照。</summary>
    Task<CarTrackInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>新增或修改管理记录。</summary>
    Task<string> SaveAsync(CarTrackInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量软删除。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}

/// <summary>轨迹管理记录 Excel 导出。</summary>
public interface ICarTrackInfoExcelService
{
    /// <summary>导出当前筛选结果，最多 10000 行。</summary>
    Task<CarTrackInfoExcelExport> ExportAsync(CarTrackInfoQuery query, CancellationToken cancellationToken = default);
}

/// <summary>轨迹管理记录导出附件。</summary>
public sealed record CarTrackInfoExcelExport(Stream Content, string FileName);
