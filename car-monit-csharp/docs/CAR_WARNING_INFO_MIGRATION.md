# 预警车辆（CarWarningInfo）迁移记录

## Java 契约

来源：CarWarningInfoController、CarWarningInfoServiceImpl、CarWarningInfoMapper.xml、CarWarningInfo.java 与 car_warning_info DDL。

- 路由 /manager/carwarning：GET list、GET /{id}、POST、PUT、DELETE /{ids}。
- 列表固定过滤 t.del_flag='0'，LEFT JOIN car_info 读取 escaped_type、escaped_amount、plate_color；车牌号和门架名称为包含匹配。
- 默认 queryRante 为空时切为 curDate，并设置 yyyyMMdd；histhory 使用 <> 当前日期批次，保留 Java 原拼写。
- sectionCode/code 多值被拆成 OR 条件，实际匹配 t.track_names 文本；设施 type 1/2/3 分别映射 StationCapture/GantryCapture/ServiceAreaCapture。
- 列表按 gantry_time DESC、id 排序；track_josn 为 mediumtext，仅详情读取。
- car_warning_list 缓存当前日期、当前车辆状态的 Top-100，TTL 600 秒。
- 实时告警判定读取 car_warning_rule:{userId}type1，默认告警时间窗 10 分钟，可由 sys_config:warning_trigger_timespan 覆盖。
- 详情从 car_history_trail:{carNo} 读取完整轨迹，缺失时回退 car_history_trail_page:{carNo}，按当前 gantryStationId 定位相关轨迹，再去重 ServiceAreaCapture 或 StationCapture 点位。

## C# 切片

- 参数化 SQL 查询、分页、详情、事务新增/修改、软删除，以及按 track_id 硬删除补偿记录。
- Redis 适配器保留 Java 固定 key 和 600 秒 TTL；大字段轨迹 JSON 不进入普通列表查询。
- 在线快照读取 Redis 未命中/失败时回源 MySQL Top-100，回填失败只记录日志，不改变本次数据库结果。
- 详情轨迹抽取使用 JsonDocument 读取 Java JSON 字段，不要求先把全部 Java TrailInfo 类迁移成 C# 实体。
- 新增/修改审计使用 JWT 会话中的真实用户、单位及租户声明，不继续使用 Java 代码中的固定 userId=1。

## 未完成/待集成验证

- Java Fastjson2 WriteClassName 输出与 C# 数组 @type 写入，仍需脱敏 Redis golden payload 和 Java consumer 联调。
- GET /manager/carwarning/export 使用原始 carWarningInfo.xlsx 12 列模板，车牌颜色/车型/逃费类型按启用字典翻译，日期按 Java yyyy-MM-dd HH:mm:ss 展示；导出结果限制 10000 条。
- 轨迹缓存必须在共享 Redis 中可读；本地 Redis 未启用时详情只返回空 trailFwqList，MySQL 预警详情仍正常。
- 真实 MySQL 数据权限/租户隔离依赖 Java 拦截器行为，尚未通过双租户集成测试。
