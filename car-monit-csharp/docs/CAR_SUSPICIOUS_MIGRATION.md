# 可疑车辆（CarSuspicious）及人工核实明细迁移记录

## 管理数据模型

- 当前候选主表：`car_suspicious`
- 历史归档表：`car_suspicious_back`
- 人工核实子表：`car_suspicious_check`
- 追缴异常表：`car_except_record`
- 轨迹事实：仍在 API / GaussDB / ES；backend 不创建历史轨迹镜像表。

## Java 查询语义和 C# 实现

主表 Mapper 只查 `del_flag='0'`，按 `out_time DESC, id` 排序。车牌支持 exact 与单独的 contains 参数 carNoQuery；escapedTypeName、orgName、roadName 在各自字段 contains；sectionCode、sectionName、trackNames 都在 track_names 快照字段 contains。applyTime1/2 作用于 in_time 并包含结束时刻。特殊 sectionCode = all 表示不加路段条件。

历史列表来自 car_suspicious_back，不与当前主表混查。当前详情附带 car_suspicious_check 子表行，track_josn 仅在详情读取；Top 10 使用只返回车牌/车型/逃费类型/路段名称的专用投影。

空车牌 listCarNo 会改写为不可能匹配的 -1，防止查询参数缺失时意外返回全量可疑车辆。

## 人工核实状态机

`PUT /manager/suspicious/check` 已迁移第一版原子工作流：行锁读取主档，单 MySQL 事务物理删除旧核实/异常流水，确认逃费时补建 car_info、写入 car_suspicious_check 和 car_except_record，再更新主表 check_status/is_except；否认逃费时清空旧详情/异常行和附件。数据库提交后使用 Redis MSET 更新 car_list_jc、car_list、car_list_version。缓存失败会在 HTTP 响应中明确标注“数据库已提交，缓存未刷新”，不应重放核实请求。

## 30 天历史归档

`ICarSuspiciousArchiveService` 提供可供 Quartz/HostedService 调用的 30 天归档用例：cutoff 为 Asia/Shanghai 当天 00:00:00 减 30 天。Repository 使用单一 MySQL 事务，先把 `del_flag=0 AND in_time<=cutoff` 的行复制到 `car_suspicious_back`，再删除当前表所有 `in_time<=cutoff` 的行，以兼容 Java 现有 mapper 条件。历史 ID 主键冲突会导致 INSERT 失败并回滚，避免在未归档前删除当前记录。

当前只迁移归档执行单元，不臆测 Java Quartz cron；Scheduler/Quartz 模块迁移后再接入原调度表达式。

## 必须独立迁移、尚未开放的工作流

- `POST /syncSuspiciousCarTask`：受签名/来源 IP 控制，读取 API 轨迹、当前轨迹 Redis、预警规则和设备信息；需幂等锁和 watermark，不能公开触发。
- `GET /exportAbnormalPassage`：使用原始轨迹点、附件和地图几何生成 Word/PDF 证据报告；不可用空白模板代替。
- Redis car_uspicious 实时预警快照缓存一致性、旧任务历史数据差分、重复核实金额正负号仍需生产验收。

生产启用前需在脱敏数据库样本上核对 isExcept/checkStatus 状态机、差额正负号、重复人工核实、现存 car_info 唯一性和 Redis 真实 JSON 反序列化。
