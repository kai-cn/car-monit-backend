/*
 * @description 管理后台调用 car-monit-api 的地址、服务间凭据、超时和分页边界。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
namespace CarMonit.Infrastructure.Traffic;

/// <summary>数据层 API 的运行期客户端配置。</summary>
public sealed class TrafficApiOptions
{
    /// <summary>配置节名称。</summary>
    public const string SectionName = "TrafficApi";

    /// <summary>car-monit-api 根地址。</summary>
    /// <value>默认回环地址用于本地开发；生产必须通过配置覆盖。</value>
    public string BaseUrl { get; set; } = "http://127.0.0.1:9902";

    /// <summary>API 服务间令牌。</summary>
    /// <value>允许本机开发环境为空；非回环地址必须设置。</value>
    public string? InternalToken { get; set; }

    /// <summary>建立 TCP 连接的超时毫秒数。</summary>
    /// <value>默认 1000 毫秒。</value>
    public int ConnectTimeoutMs { get; set; } = 1000;

    /// <summary>列表查询的读取超时毫秒数。</summary>
    /// <value>默认 2500 毫秒。</value>
    public int ListReadTimeoutMs { get; set; } = 2500;

    /// <summary>轨迹查询的读取超时毫秒数。</summary>
    /// <value>默认 6000 毫秒。</value>
    public int TrailReadTimeoutMs { get; set; } = 6000;

    /// <summary>幂等只读查询允许的最大重试次数。</summary>
    /// <value>默认 1；导出提交等有副作用的 POST 不在此客户端中自动重试。</value>
    public int RetryCount { get; set; } = 1;

    /// <summary>重试之间的等待毫秒数。</summary>
    /// <value>默认 200 毫秒。</value>
    public int RetryBackoffMs { get; set; } = 200;

    /// <summary>API 允许的最大页大小。</summary>
    /// <value>默认 100。</value>
    public int MaxPageSize { get; set; } = 100;

    /// <summary>普通 from/size 分页允许的最大偏移窗口。</summary>
    /// <value>默认 10000，超过后必须切换 PIT/search_after。</value>
    public int MaxWindow { get; set; } = 10000;

    /// <summary>单次查询最大时间范围天数。</summary>
    /// <value>默认 365 天。</value>
    public int MaxDays { get; set; } = 365;

    /// <summary>门架抓拍分页接口路径。</summary>
    /// <value>默认 /base/snapshotflow/list。</value>
    public string SnapshotListPath { get; set; } = "/base/snapshotflow/list";

    /// <summary>收费流水分页接口路径。</summary>
    /// <value>默认 /base/feerecords/list。</value>
    public string FeeListPath { get; set; } = "/base/feerecords/list";

    /// <summary>按车牌查询历史轨迹的 Java backend 兼容接口路径。</summary>
    /// <value>默认 /base/sysutil/carTrackQueryByCarNo，响应包含 TableDataInfo.total。</value>
    public string TrailByCarNoPath { get; set; } = "/base/sysutil/carTrackQueryByCarNo";

    /// <summary>支持轨迹维度筛选的统一列表接口路径。</summary>
    /// <value>默认 /api/v1/unified/trail/list。</value>
    public string UnifiedTrailListPath { get; set; } = "/api/v1/unified/trail/list";

    /// <summary>大屏分组统计接口读取超时毫秒数。</summary>
    /// <value>默认 3000 毫秒；统计 GET 默认不自动重试。</value>
    public int StatsReadTimeoutMs { get; set; } = 3000;

    /// <summary>大屏分组统计接口路径。</summary>
    /// <value>默认 /api/v1/large/stats/group。</value>
    public string StatsGroupPath { get; set; } = "/api/v1/large/stats/group";

    /// <summary>异步导出任务提交超时毫秒数。</summary>
    /// <value>默认 6000 毫秒；提交请求不自动重试。</value>
    public int ExportSubmitTimeoutMs { get; set; } = 6000;

    /// <summary>异步导出状态轮询超时毫秒数。</summary>
    /// <value>默认 2000 毫秒。</value>
    public int ExportStatusTimeoutMs { get; set; } = 2000;

    /// <summary>异步导出文件流读取等待超时毫秒数。</summary>
    /// <value>默认 1800000 毫秒；文件主体由调用方流式消费。</value>
    public int ExportDownloadTimeoutMs { get; set; } = 1_800_000;

    /// <summary>异步导出任务提交接口路径。</summary>
    /// <value>默认 /api/v1/large/export/submit。</value>
    public string ExportSubmitPath { get; set; } = "/api/v1/large/export/submit";

    /// <summary>异步导出任务状态接口路径模板。</summary>
    /// <value>默认 /api/v1/large/export/status/{taskId}。</value>
    public string ExportStatusPath { get; set; } = "/api/v1/large/export/status";

    /// <summary>异步导出任务文件接口路径模板。</summary>
    /// <value>默认 /api/v1/large/export/download/{taskId}。</value>
    public string ExportDownloadPath { get; set; } = "/api/v1/large/export/download";

    /// <summary>大屏预聚合逃费统计接口。</summary>
    public string BigScreenEscapePath { get; set; } = "/api/v1/bigscreen/stats/escape";
    /// <summary>大屏追缴统计接口。</summary>
    public string BigScreenAuditPath { get; set; } = "/api/v1/bigscreen/stats/audit";
    /// <summary>大屏堵漏增收统计接口。</summary>
    public string BigScreenIncomePath { get; set; } = "/api/v1/bigscreen/stats/income";
    /// <summary>大屏路段预警 Top-N 接口。</summary>
    public string BigScreenWarningTopPath { get; set; } = "/api/v1/bigscreen/stats/warning-top";
    /// <summary>大屏实时预警列表接口。</summary>
    public string BigScreenWarningListPath { get; set; } = "/api/v1/bigscreen/warning/list";

    /// <summary>支持 PIT/search_after 的 V3 查询接口路径。</summary>
    /// <value>默认 /api/v3/traffic/list。</value>
    public string V3TrafficPath { get; set; } = "/api/v3/traffic/list";
}
