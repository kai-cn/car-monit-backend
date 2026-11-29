# 车辆行驶轨迹（CarTrackInfo）迁移记录

## 两种数据模型必须分开

- `car_track_info`：后台 MySQL 中的轨迹管理/展示元数据，支持 CRUD 和旧管理页面导出。
- `zdata_trail_tracks`：历史轨迹元数据表，API 数据层负责 ES 搜索与 GaussDB 轨迹点批量回查；C# backend 不创建镜像表、不物化全量轨迹点。

## Java 契约和 C# 实现

管理记录路径为 `/manager/cartrackinfo`：list/export/detail/add/edit/remove。C# 查询按 Java Mapper 精确字段筛选，路段名称执行 contains，按 create_time ASC、id 排序；applyTime1/applyTime2 是精确到秒的包含区间。普通列表不拉取 MEDIUMTEXT track_josn，详情才按 ID 读取。

历史轨迹列表路径为 `listByCarId` / `listByCarByTime`，由 C# 直接调用 car-monit-api；请求需要车牌与日期范围，默认最近 365 天，pageSize 最大 100。不再回退已弃用的本地 zdata_trail_tracks 物化数据，避免出现 GaussDB/ES/Redis 多副本不一致。

Java backend 当前 TrafficApiClient 使用 `GET /base/sysutil/carTrackQueryByCarNo`，请求字段为 carNo/applyTime1/applyTime2/pageNum/pageSize。API 内 queryEngine feature switch 决定 ES 元数据+GaussDB trailpoints 或 legacy 只读路径；C# 跟随相同路由和分页总数契约。

## 当前明确未迁移

- `PUT /changeTrailInfo`：需要轨迹设备节点聚合、路网 geometry/shortest path、异常设备分组和地图坐标算法。
- `GET /carSnapShot`：需要按 stateType/pointUuid 在多个 ODS/快照来源回源的服务。
- syncCurrentTrack/syncHistoryTrack：Java ServiceImpl 有 Redis 当前轨迹状态计算、停留告警、车辆状态更新和告警增删副作用；必须单独迁移为有幂等和分布式锁的 hosted worker，不能在请求链路中伪造。
- 本次只完成管理记录 CRUD 与 API-first 历史轨迹列表，不声称已完成地图几何和实时同步任务。
