# 可疑车辆（CarSuspicious）及人工核实明细迁移记录

## 管理数据模型

- 当前候选主表：`car_suspicious`
- 历史归档表：`car_suspicious_back`
- 人工核实子表：`car_suspicious_check`
- 追缴异常表：`car_except_record`（由已迁移模块维护）
- 轨迹事实：仍在 API / GaussDB / ES；backend 不创建历史轨迹镜像表。

## Java 查询语义和 C# 实现

主表 Mapper 只查 `del_flag='0'`，按 `out_time DESC, id` 排序。车牌支持 exact 与单独的 contains 参数 carNoQuery；escapedTypeName、orgName、roadName 在各自字段 contains；sectionCode、sectionName、trackNames 都在 track_names 快照字段 contains。applyTime1/2 作用于 in_time 并包含结束时刻。特殊 sectionCode = all 表示不加路段条件；C# 会按 Java CommonUtil 的含义移除该条件。

历史列表来自 car_suspicious_back，不与当前主表混查。当前详情附带 car_suspicious_check 子表行，track_josn 仅在详情读取；Top 10 使用只返回车牌/车型/逃费类型/路段名称的专用投影。

空车牌 listCarNo 会改写为不可能匹配的 -1，防止查询参数缺失时意外返回全量可疑车辆。

## 已迁移的切片

- 参数化当前/历史列表和分页、详情、Top10。
- 候选主档新增/修改、审计字段和软删除。
- 人工核实明细读写、金额 decimal(19,2) 精度校验、父记录级共享事务删除端口。
- 基础 API 路由：list/listCarNo/listAll/listFileCarNo/listHistory、当前/历史详情、add/edit/remove。

## 必须独立迁移、尚未开放的有副作用工作流

- `PUT /check`：人工核实会替换 car_suspicious_check、更新主表 checkStatus/isExcept、按差额生成 car_except_record/追缴流水，并更新 Redis 重点车辆缓存。需要将所有 SQL 写入放在单一 MySQL 事务中，并在提交后 outbox/事件驱动缓存失效，不能在多次 HTTP 调用之间拆开。
- `POST /syncSuspiciousCarTask`：受签名/来源 IP 控制，读取 API 轨迹数据、当前轨迹 Redis、预警规则和设备信息；应迁移成有幂等键/分布式锁的 worker，不能从公开 controller 任意触发。
- `GET /exportAbnormalPassage`：使用原始轨迹点、附件和地图几何生成 Word/PDF 证据报告；不以空白占位文件代替。
- 导出模板、历史归档写入策略、Redis car_uspicious 缓存双读/双写一致性仍需做真实数据差分。

生产启用前需在脱敏数据库样本上核对 isExcept/checkStatus 状态机、差额正负号、人工审核退回条件、附件 ID 兼容和跨租户数据范围。
