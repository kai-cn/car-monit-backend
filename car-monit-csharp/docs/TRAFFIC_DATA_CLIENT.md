# backend -> car-monit-api 查询适配

更新时间：2026-11-29

## 系统边界

C# backend 是管理后台和大屏聚合层，不直接访问 GaussDB 或 Elasticsearch 的事实流水表。所有三表查询均通过 HTTP 调用 car-monit-api，由 API 内部选择 GaussDB、ES 或预聚合/缓存。Redis 仅共享字典、权限范围、实时状态、配置、幂等键和水位等缓存/协调数据，不存储大表事实行。

## 路由和字段映射

| C# 表类型 | API 路由 | 时间参数 | 车牌参数 | 表 |
|---|---|---|---|---|
| Snapshot | GET /base/snapshotflow/list | applyTime1 / applyTime2 | platenumber | ods_rt_szdn_snapshot_flow_addcode |
| Fee | GET /base/feerecords/list | inApplyTime1 / inApplyTime2 | vehicleplate | ods_lwzxsfsj_fee_records_01 |
| Trail（Java backend 兼容路由） | GET /base/sysutil/carTrackQueryByCarNo | applyTime1 / applyTime2 | carNo | jl_data01.zdata_trail_fitting.envehicleid |
| Trail（通用维度） | GET /api/v1/unified/trail/list | startTime / endTime | fuzzyFields.platenumber | jl_data01.zdata_trail_fitting |

通用名称参数为 orgname、sectionname、roadname、gantryname、tollname。API 的旧列表适配器将名称通过共享小码表解析成 orgcode、sectioncode、roadcode、gantrycode、tollcode，再下推到 ES/GaussDB；不为这五个名称字段做事实表 ngram 索引。

收费车牌原值示例 赣B21E85_0；下划线后缀是颜色枚举码。C# 不擅自解释 _0 的业务含义，仅在明确提供 ColorCode 时透传。

## 查询门禁

- startTime/endTime 必填，统一按 Asia/Shanghai 解释无时区时间；日期型 endTime 按当天结束解析。
- 最大时间跨度 365 天；单字符车牌模糊查询拒绝。
- pageSize 1–100；普通 from/size 窗口不超过 10000。
- 深分页走 POST /api/v3/traffic/list，使用 PIT + search_after；请求体使用 dimensionCodes（编码，不是名称），table 取 snapshot/fee/trail。
- 不在 backend 回退数据库；ES 故障的降级由 API 按架构治理，模糊查询不能回退到 8 亿行 GaussDB LIKE。
- 只读 HTTP 查询允许有限重试（502/503/504、超时、连接错误）；导出提交等副作用 POST 不在这个只读客户端重试。

## 统计和导出

- Top-N 分组统计走 GET /api/v1/large/stats/group；backend 传 type、startTime、endTime、groupBy、countField、topN 和 fuzzyFields.*，由 API 决定 ES aggregation/预聚合路由。
- 导出提交走 POST /api/v1/large/export/submit，mode=display 表示 ES PIT 展示字段，mode=full 表示 GaussDB 分区游标全字段。
- 导出状态走 GET /api/v1/large/export/status/{taskId}；文件走 GET /api/v1/large/export/download/{taskId}，C# 返回未缓冲 Stream，调用方必须释放下载对象。
- 提交导出任务的 POST 是有副作用的操作，不自动重试。full 模式只允许在后台的业务审批和权限校验通过后调用；当前 C# 尚未迁移完整认证/审批 Controller，因此不能直接开放给普通用户。
- 导出文件经 API 对象/文件存储路径下载；backend 不把文件写入 Redis，也不将全文件加载到内存。

## 服务间认证和超时

配置节：TrafficApi。生产必须配置 BaseUrl、InternalToken，客户端发送 X-Internal-Token 与 X-Trace-Id。内部 API 在未配置令牌时只允许 loopback 请求。

默认连接超时 1000ms，列表读取超时 2500ms，轨迹读取超时 6000ms，重试 1 次、退避 200ms。生产值应与 API traffic.security.internal-token 和 TRAFFIC_INTERNAL_TOKEN 保持一致。

## Redis 共享规则

共享 key 采用 cm:{env}:{domain}:{id}，值使用 JSON 字符串，避免 Java JDK 原生序列化在跨语言间不兼容。Redis 是 cache/coordination，不是事实数据库；禁止保存数百万行结果、trailpoints、导出文件和长期 PIT 对象。写入业务数据后先提交事实 DB，再失效缓存。权限缓存 TTL <=60 秒。

## 对应源码

- car-monit-api/pro-business-api/.../OdsRtSzdnSnapshotFlowAddcodeController.java
- car-monit-api/pro-business-api/.../OdsLwzxsfsjFeeRecords01Controller.java
- car-monit-api/pro-business-api/.../LargeScaleQueryController.java
- car-monit-api/pro-business-api/.../UnifiedQueryController.java
- car-monit-api/pro-business-api/.../TrafficQueryV3Controller.java
- car-monit-api/pro-business-api/.../LargeScaleQueryController.java（stats/group、export/submit、export/status、export/download）


## 既有管理大屏 V3 API 契约

C# 的 BigScreenV3ApiClient 覆盖现有 Java BigScreenStatsService 使用的端点：

| 旧后台场景 | API V3 路径 | 参数 / 行为 |
|---|---|---|
| 逃费类型统计 | GET /api/v1/bigscreen/stats/escape | startDate、endDate、orgId、escapedType |
| 追缴统计 | GET /api/v1/bigscreen/stats/audit | startDate、endDate；暂不支持机构范围，非空时拒绝 |
| 堵漏增收 | GET /api/v1/bigscreen/stats/income | queryDateType(suo/zhan)、startDate 或 applyTime1/2 |
| 路段预警 Top-N | GET /api/v1/bigscreen/stats/warning-top | startTime、endTime、topN（默认最近 7 天，最多 100） |
| 实时预警 | GET /api/v1/bigscreen/warning/list | roadCode、sectionCode、tollCode、gantryCode、fwqbm、escapedType、carNo、captureType、limit |

API V3 的 audit 和 income 当前不接受 orgId/orgCode（income 也不接受 escapedType）。C# 不会忽略这些字段而返回全域统计；有机构范围的场景必须等待 API 提供 scoped endpoint，或在经过验证的 legacy 实现中执行。

预警列表 API 200 空数组代表无数据；503 表示 ES 不可用。Java backend 原逻辑在该特定故障下可读取 Redis 实时快照；C# 客户端目前只保留 503 错误语义，Redis 快照回退服务尚未迁移，不能静默回空数组。


## 车辆行驶轨迹管理接口

Java backend 的车辆历史轨迹列表由 TrafficApiClient 实际调用 `/base/sysutil/carTrackQueryByCarNo`，该端点支持 queryEngine feature switch，并返回 TableDataInfo.total。C# 按该线上 Java 路由与 applyTime1/applyTime2 参数名兼容，不选择缺少总数契约的旧版 LargeScale 便捷接口。

C# 的 `/manager/cartrackinfo/listByCarId` 和 `/listByCarByTime` 都经 `ITrafficDataApiClient` 调用 car-monit-api，不再将 zdata_trail_tracks 复制/回写到管理 MySQL。当前查询索引需要车牌；time-only 请求会明确返回参数错误，而不是读取已弃用的本地物化表。

`car_track_info` 是单独的管理记录表，保留 CRUD、抓拍元数据、Excel 列表及 track_josn 详情字段。自动轨迹同步、路线几何规划、抓拍点回源和当前/历史轨迹 Redis worker 属于独立运行期作业，尚未由此 CRUD 切片覆盖。
