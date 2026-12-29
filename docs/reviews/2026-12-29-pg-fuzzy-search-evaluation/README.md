# 基于最新轨迹/流水表结构的 PG 模糊检索架构评估与设计

> 日期：2026-12-29  
> 评估对象：`car-monit-api` `docs/unified-lakehouse-v1`（`b60ae0b`）、`car-monit-backend` `master`（`d1d1c6c`）、`car-monit-front-new` `master`（`8e58028`）  
> 目标场景：单日新增约 1 亿行的收费流水表，保留 3 年；**按前端当前页面实际条件**：`feerecords`/`snapshotflow` 为“车牌自由文本 + 计费/抓拍时间范围 + 路段/门架编码多选”，轨迹页为“车牌自由文本 + 通行时间范围”；当前页面不传 `section_name/management_center` 名称模糊。写入压力远大于查询，秒级延迟可接受、写入延迟尖刺不可接受。  
> 实测环境：PostgreSQL 16.16（本机，PG18 回归代理口径同仓），`pg_trgm 1.6`、`btree_gin 1.3`、`pg_bigm 1.2`（源码编译安装）；500,000 行中文/车牌样本；所有脚本与原始输出见本目录 `scripts/`、`evidence/`。  
> 修订说明（2026-12-29）：已按前端当前 `snapshotflow`、`feerecords`、轨迹页实际查询控件与对应后端 DTO/API/表列重写 §2.5、§3、§5.1、§5.3.1、§5.5；不再把 `section_name/management_center` 当作当前页面查询条件。

---

## 1. 三仓库现状与架构历史

### 1.1 拉取结果（2026-12-29）

| 仓库 | 分支 | HEAD | 最近提交（摘要） |
|---|---|---|---|
| `car-monit-backend` | `master` | `d1d1c6c` | `d1d1c6c` Maven staging 白名单瘦身；`dc7f709` 运行期 jar/日志迁 WSL；`4db659f` 清除 ES/Kafka/CDC/同步数据面代码与依赖；`98b5a12` 升级 JDK21 + Spring Boot 4.1.2；`5c1eaee` 轨迹点详情代理接入 68 号回查 |
| `car-monit-api` | `docs/unified-lakehouse-v1` | `b60ae0b` | `b60ae0b` Flink/Lakehouse WSL 精简构建脚本；`666301e` logback 日志目录；`7e8394a` 任务现状与交接-20261229；`d3a9113` cid uuid 修复 + 新 schema E2E；`592efc8` 三表 100 万 CDC→ES 实测；`e6e1c9c` 闭环 68 号遗留 |
| `car-monit-front-new` | `master` | `8e58028` | `8e58028` 轨迹点详情面板接入 trailPoint；`dedc734` 导出 JSON 错误提示；`a007cc6` 出口金额标签；`6e8200f` 收费流水车牌颜色独立列；`8d27fb6` 前端默认时间 |

### 1.2 架构演进时间线（来自 `docs/plan/unified-lakehouse-v1-架构梳理与任务拆解.md`）

| 阶段 | 日期 | 关键结论 |
|---|---|---|
| P0 单仓多语言 | 2025-08 → 2026-11 | 8 亿级流水查询、双级缓存、熔断降级；一套 API 被移植到 7 种语言 |
| P1 安全加固 | 2026-11-16 | 公开仓库明文凭据清理、自托管 runner、`pull_request_target` 清零 |
| P2 全栈升级 + 列存证伪 | 2026-12-09/10 | Flink 2.2.1 / Kafka 4.4 / ES 9.5.7 / Redis 8.2；**列存做在线层被否定**，改行存 + Parquet 冷层 |
| P3 统一架构 v0.1 | 2026-12-10 | Bronze 权威、`vehicleRef`、`approvalToken`、ES 门禁 |
| P4 湖仓基座 spec | 2026-12-10 | 量级升到 1,000 万/日（峰值 1 亿）；保留期重设：openGauss 7d→3d、ES 30d→7d、StarRocks 13m→90d；**模糊检索三级化** |
| P5 对抗审核 | 2026-12-11 | v1.2，65 条变更表决；DDL 重做；工期 40→46 周 |
| P6 三支合并 | 2026-12-12 | v1.3，21 条缺陷修复；容量模型单一事实源 |
| P7 目标库校准 | 2026-12-12 | v1.4；**ADR-058 目标库定为 openGauss 7 分布式，PG 18.7 仅回归代理**；12 条方言缺陷 |

关键被推翻的决策（与本评估直接相关）：

- **openGauss 在线保留 7 天 → 3 天**（ADR-024/026）：7 亿行 × 5 索引 ≈ 70k 索引更新/s，autovacuum 追不上，写放大拐点。
- **ES 保留 90 天 → 7 天**（ADR-025/030）：90 亿文档 ngram 倒排不可承受，ES 降为“热模糊索引”。
- **纯 openGauss 7 + GIN 做亿级模糊**：`docs/unified-platform/v1.0/11-架构复核与决策记录.md` 记录“亿级 LIKE 延迟不可控；GIN 放大 0.8–1.5 TB；仅作为精确短窗兜底”。
- **模糊检索三级化（ADR-030）**：≤7d 包含式模糊走 ES ngram；8–90d 走 StarRocks N-gram；>90d 异步 Trino/稽核任务；**禁止回退 openGauss 7 `LIKE`**；维度名称模糊**不检索名称**，先查码表得编码。
- **数据库设计约束**（`03-数据库设计.md`）：每张表索引不超过 6 个，写放大控制在 1.8x 以内。

### 1.3 当前任务现状与遗留（`docs/flink/71-任务现状与交接-20261229.md`）

已完成：68/69 新实现在干净 schema 全链路 E2E 通过——标识 8/8 态、cid 公式 10000/10000、迁移校验 15/15、ES/API 与 PG 一致、Outbox 契约 v2 无 DLQ；旧实现三表 100 万 CDC→ES 实测完成；trail 回填提速（整表 74 秒）。

遗留项（与本设计相关的已标 ★）：

| 级别 | 项 | 说明 |
|---|---|---|
| P0 | 首点迟到 cid 语义（68 P0-3） | 实现已固化，需业务确认“迟到更早点是否新开 cid 并合并” |
| P0 ★ | 2 亿存量 cid 迁移 + 切读 | `ALTER COLUMN TYPE` 重写全表持 ACCESS EXCLUSIVE；生产须新增列→分批回填→建唯一索引→短窗切列，与 07/08 双写切读同窗口 |
| P1 | `read_path_row_count` 校验时机 | 只能在切读瞬间通过 |
| P1 ★ | 收费流水时间参数名不一致 | `feerecords/list` 读 `inApplyTime1/2`，`applyTime1/2` 被忽略退回默认近 7 天 |
| P1 | `stateType` 前缀不对称 | 轨迹点 JSON 输出 `ZdTrails:FeeRecord`，回查入参要短码 |
| P1 ★ | ES 清理方式 | 不要 `delete_by_query` 后默认回填（external_gte version=0 遇墓碑恒 409） |
| P2 | `*-write` 别名不全 | 仅 `trail-fitting-v2-202612` 有 write 别名 |
| P2 | 造数图片字段为空 | 省界称重/服务区图片字段为空 |
| P2 | kafka-clients telemetry 告警 | 不影响收发 |
| P2 | `flink-trail-iotda-bridge` 离线构建 | 缺 `qpid-jms-client:0.50.0` |
| P2 | front-new 未提交改动 | `.env.development` / `mapBox.vue` / `mapText.vue` / `mapBaseLayer.js` |

---

## 2. 最新流水/轨迹表 SQL 结构

依据：`docs/flink/evidence/20261228-identity-v3/schema/jl_data01-schema.sql`（验收库实际结构）、`car-monit-flink/deploy/sql/opt2/01-flow-tables.sql`、`02-trail-tables.sql`、`03-indexes.sql`、`05-identity-v3.sql`、`06-cid-uuid.sql`、`07-trail-v3.sql`、`08-cutover-v3.sql`、`06-cold-hot-partitions.sql`。

### 2.1 收费流水主表 `ods_lwzxsfsj_fee_records_01`（42 列，验收 dump）

- 主键：`big_id bigint`（opt2 主表 PK `pk_opt2_flow_fee`）。
- 时间列：`transtime timestamp(6)`（**收费时间/分区键**）、`entime`、`receivetime`、`lastgantrytime`、`load_time`。
- 车牌：`plate varchar(16)`（**唯一车牌字段**；原 `platenumber`/`vehicleplate` 已收口为 `plate`）。
- 维度码：`gantry_id smallint`、`entry_station_id smallint`、`entry_lane_id`、`plate_color smallint`、`vehicle_class smallint`、`vehicle_type smallint`、`trade_type`、`trans_type`、`service_type`、`pass_state`、`deal_status`、`match_status`、`obu_id` 等。
- 金额：`fee`、`pay_fee`、`discount_fee`、`fee_mileage`、`trans_fee`（均为整数分/元口径按现有定义）。
- 标识：`cid uuid`、`cid_legacy varchar(36)`（05 迁移由 legacy cid 回填）；`uq_opt2_flow_fee_cid (cid) WHERE cid IS NOT NULL`。
- 其它：`big_id, transtime, entime, receivetime, lastgantrytime, load_time, gantry_id, gantry_type, gantry_order_num, entry_station_id, entry_lane_id, plate_color, media_type, trade_type, trans_type, service_type, axle_count, total_weight, obu_id, fee, pay_fee, discount_fee, fee_mileage, path_fit_flag, match_status, deal_status, pass_state, obu_pass_state, trade_result, obu_trade_result, rate_fit_count, rate_version, grade_level, plate, vehicle_class, vehicle_type, trans_fee, terminal_no, terminal_trans_no, entry_lane_type, cid_legacy, cid`。
- 现有索引（dump/opt2）：`(plate, transtime)`、`(transtime)`、`uq_opt2_flow_fee_cid (cid) WHERE cid IS NOT NULL`；`03-indexes.sql` 另定义 `(gantry_id, transtime)`；`65_opt2_25m_postload.sql` 定义了 `(gantry_id, transtime) INCLUDE (plate_color, trade_type, trans_type, vehicle_class, vehicle_type)` 覆盖索引（实测热态 12.7s→0.2s）。
- 分区：验收库当前未分区；生产通过 `06-cold-hot-partitions.sql` 按 `transtime` 做冷热分区：`_p_hist`（columnar 历史）+ `_p_hot`（heap+PK）+ `_p_max`（heap+PK）；本场景要求月度范围分区时，以 `transtime` 为分区键。

**重要事实**：`section_name`、`management_center`（`org_name`）**不在 fee_records 表上**。收费流水的路段/管理中心通过 `gantry_id` 关联：
```sql
LEFT JOIN jl_data01.dim_gantry dg ON dg.gantry_id = t.gantry_id
LEFT JOIN jl_data01.dim_section ds ON ds.section_id = dg.section_id
LEFT JOIN jl_data01.dim_toll dt ON dt.toll_id = COALESCE(t.entry_station_id, dg.toll_id)
LEFT JOIN jl_data01.dim_org dor ON dor.org_id = COALESCE(dt.org_id, dg.org_id)
```
见 `pro-business-api/.../mapper/xml/OdsLwzxsfsjFeeRecords01Mapper.xml` 的 `opt2From`。

### 2.2 收费流水扩展表 `ods_lwzxsfsj_fee_records_01_ext`（75 列，1:1）

- 主键 `big_id bigint`（`pk_opt2_fee_ext`），与主表按 `big_id` 1:1。
- 内容：OBU/CPU 卡、余额、费额明细、交易密文、车型尺寸、终端号、`toll_interval_id`、`verify_code` 等 74 个扩展字段（`algorithm_identifier` … `verify_code`）。
- 查询路径：列表/导出 SQL 明确**不取 fee_ext 74 列**（`OdsLwzxsfsjFeeRecords01Mapper.xml` 注释：“列表/导出专用 SELECT：不取 fee_ext 74 列，PG 可消除 LEFT JOIN fee_ext，避免千万级宽表随机回表；扩展字段仍由 ById 提供”）。详情按 `big_id` 回查。

**设计结论**：`fee_ext` 不进入任何模糊索引/搜索投影；搜索只走主表，命中 `big_id` 后再按需回查 `fee_ext`。

### 2.3 门架抓拍 `ods_rt_szdn_snapshot_flow_addcode`（27 列，验收 dump）

- 主键：`big_id bigint`（`pk_opt2_flow_gantry`）；唯一索引 `uq_opt2_flow_gantry_datauuid (datauuid)`。
- 时间：`snapshottime timestamp(6)`（**分区键**）、`receivedtime`、`loadtime`。
- 车牌：`plate varchar(16)`。
- 维度码直接在主表：`gantry_id`、`road_id`、`section_id`、`toll_id`、`org_id`、`siteid`、`laneid`、`direction`、`plate_color`、`plate_type`、`plate_confidence`、`car_brand`、`car_color`、`car_type`、`datasource`、`cameratype`。
- 其它：`lon`、`lat`、`device_ip`、`gradelevel`、`datauuid uuid`、`snap_picture_path varchar(512)`。
- 现有索引：`(plate, snapshottime)`、`brin (snapshottime) WITH (pages_per_range=32)`、`uq_opt2_flow_gantry_datauuid`；`03-indexes.sql` 另有 `(gantry_id, snapshottime)`、`(section_id, snapshottime)`；`65` 覆盖索引 `(gantry_id, snapshottime) INCLUDE (section_id, plate_color, car_type)`（实测冷态 86s→0.08s）。
- 分区：验收库未分区；生产 `06-cold-hot-partitions.sql` 按 `snapshottime` 冷热分区（hist columnar / hot heap / max heap）。

### 2.4 轨迹拟合 `zdata_trail_fitting`（最新 v3：21 列，按 `entime` 月分区）

- 最新 v3 结构（`07-trail-v3.sql` + `08-cutover-v3.sql` 切读后当前表）：
  - 列：`big_id bigint NOT NULL`、`entime timestamp(6) NOT NULL`、`extime timestamp(6)`、`en_station_id`、`ex_station_id`、`en_lane_id`、`ex_lane_id`、`en_axle_count`、`en_vehicle_class`、`ex_vehicle_class`、`en_vehicle_type`、`ex_vehicle_type`、`en_weight`、`ex_weight`、`trail_type`、`point_count`、`plate varchar(16)`、`trailpoints_bin bytea`（codec v3）、`cid uuid NOT NULL`、`version_no smallint NOT NULL DEFAULT 1`、`updated_at timestamp(6)`。
  - 主键：`(cid, entime)`；分区：`PARTITION BY RANGE (entime)` 月分区。
  - 索引：`ix_trail_v3_cid (cid)`、`ix_trail_v3_extime (extime)`、`ix_trail_v3_plate_extime (plate, extime)`。
  - 关联：`zdata_trail_fitting_patch (cid, version_no, created_at)` 月分区（`created_at`），`zdata_trail_cid_anchor (cid PK, extime_anchor, entime, plate, updated_at)`。
- 注意：20261228 的 dump 仍是 v1（按 `extime` 分区、`cid bytea`）；20261229 的 70 号报告/71 号交接确认当前验收库已完成 07/08 切读，当前表是 v3（`entime` 月分区、`cid uuid`、`PRIMARY KEY (cid, entime)`）。
- 查询路径：当前实际读路径包括 `ZdataTrailFittingMapper.xml`（`startTime/endTime` → `t.extime`）、`ZdataTrailTracksMapper.getHistoryTrail`（`t.plate = carNo` + `t.extime` 范围）、ES `TrafficTable.TRAIL.timeField = extime`、`TrailPointLoader.load`（`extime >= ? AND extime <= ? AND cid IN (...)`）；**v3 切读后仅按 `extime` 过滤无法裁剪 `entime` 分区**；搜索设计必须同时带 `entime` 范围（或改读路径），否则会扫全部月分区。这是本次结构梳理发现的直接设计约束。

### 2.5 前端实际查询条件 → 后端字段 → 最新表列

以下按**当前前端页面实际绑定的查询控件**（不是理论场景字段）逐项映射。当前三个页面都**没有**“路段名称/管理中心名称”自由文本输入：路段是 `sectionCode` 多选下拉（label=`sectionName`，value=`sectionCode`），门架/站是 `code` 多选下拉（由 `type=2` 与所选路段拉取），管理中心没有查询控件；名称只在结果列展示（来自维表 JOIN）。因此原场景中的 `section_name/management_center` 模糊在当前页面路径上不存在，不能作为事实表建 GIN 的依据。

| 页面 | 前端查询字段 | 后端 DTO 字段（backend） | API/领域字段 | 最新表列 / 处理 |
|---|---|---|---|---|
| `base/feerecords/index.vue` | `vehicleplate`（自由文本） | `OdsLwzxsfsjFeeRecords01.vehicleplate` | `vehicleplate` | 表列 `t.plate`；legacy SQL 为 **`t.plate = #{vehicleplate}` 精确等值**（L372）；ES V3 完整车牌 `term plate_norm`、部分车牌 `match_phrase plate_norm.ngram`（最少 2 字符） |
| 同上 | `inApplyTime1` / `inApplyTime2` | `inApplyTime1` / `inApplyTime2` | 同名 | 表列 `t.transtime`（分区键）；`t.transtime >= to_timestamp(inApplyTime1)`、`<= to_timestamp(inApplyTime2)`（L455-456） |
| 同上 | `sectionCode`（多选数组） | 序列化为 `sectionCodeStr`（逗号串） | `sectionCodeStr` → API 转 `sectionList` | `t.gantry_id IN (SELECT g.gantry_id FROM dim_gantry g WHERE g.section_id IN (SELECT s.section_id FROM dim_section s WHERE s.section_code IN (...)))`（fee 表无 `section_id`，L478-487）；`sectionCode` 数组本身不传后端 |
| 同上 | `type`（固定 `2`=门架）、`code`（多选数组） | `type`、`code`（逗号串） | `code` → API 转 `codeList` | `t.gantry_id = (SELECT gantry_id FROM dim_gantry WHERE gantry_code = #{codeList[0]})` 或 `IN (...)`（L463-477）；`type` 在当前 mapper 中未参与 SQL |
| 同上 | `pageNum` / `pageSize`（默认 10） | `pageNum` / `pageSize` | 分页参数 | `ORDER BY t.transtime DESC`（L489）；后端 `TrafficQueryContract` 默认近 7 天、最大 365 天，前端 `doQuery` 另限制 ≤6 个月 |
| `base/snapshotflow/index.vue` | `platenumber`（自由文本） | `OdsRtSzdnSnapshotFlowAddcode.platenumber` | `platenumber` | 表列 `t.plate`；legacy SQL **`t.plate = #{platenumber}` 精确等值**（L135）；ES V3 同 fee 走完整 term / 部分 ngram |
| 同上 | `applyTime1` / `applyTime2` | `applyTime1` / `applyTime2` | 同名 | 表列 `t.snapshottime`（分区键）；`>= to_timestamp(applyTime1)`、`<= to_timestamp(applyTime2)`（L151-152） |
| 同上 | `sectionCode`（多选） | `sectionCodeStr` | `sectionCodeStr` → `sectionList` | `(t.section_id IN (SELECT s.section_id FROM dim_section s WHERE s.section_code IN (...)) OR (t.section_id IS NULL AND dg.section_id IN (...)))`（L167-180，等价于 `COALESCE(t.section_id, dg.section_id)`） |
| 同上 | `type`（固定 `2`）、`code`（多选） | `type`、`code` | `code` → `codeList` | `t.gantry_id = (SELECT gantry_id FROM dim_gantry WHERE gantry_code=#{codeList[0]})` 或 `IN (...)`（L153-166）；`type` 未参与 SQL |
| 同上 | `pageNum` / `pageSize` | 同名 | 分页参数 | `ORDER BY t.snapshottime DESC`（L181）；前端 `doQuery` 限制 ≤6 个月 |
| 轨迹页 `manager/routeinfo/index.vue`（调用 `listByCarByTime`） | `carNo`（自由文本）、`plateKey`（同值冗余） | `ZdataTrailTracks.carNo` / `plateKey` → `CarParaVO.carNo` | `CarParaVO.carNo` / `applyTime1` / `applyTime2` | API `/base/sysutil/carTrackQueryByCarNo`：ES 走 `plate_norm` 完整 `term` / 部分 `match_phrase plate_norm.ngram`（最少 2 字符）；legacy `getHistoryTrail` 为 `t.plate = #{carNo}` 精确等值（`ZdataTrailTracksMapper.xml` L124） |
| 同上 | `applyTime1` / `applyTime2` | `applyTime1` / `applyTime2` | 同名 | API ES `TrafficTable.TRAIL.timeField = extime`；legacy `t.extime >= / <= to_timestamp(...)`（L125-126）；v3 表分区键是 `entime`，当前查询未带 `entime` |
| 轨迹页 `manager/cartrackinfo/index-car.vue` | `applyTime1` / `applyTime2`（默认近 3 个月，限制 ≤6 个月）、`isCylx` | `ZdataTrailTracks.applyTime1/2`、`isCylx` | `CarParaVO` 只带 `carNo/applyTime1/applyTime2` | `isCylx` 在后端组装 `CarParaVO` 时未下发；`carNo` 由父组件传入 |
| 轨迹页 `manager/suspicious/historicalTrajectory.vue` | `applyTime1` / `applyTime2`（限制 ≤31 天）、`carNo`（prop） | `ZdataTrailTracks.applyTime1/2`、`carNo` | 同上 | 同上 |
| 直查拟合入口 `/base/fitting/list`（当前前端无页面直接调用） | 无前端表单 | `ZdataTrailFitting` | `trailFittingPage` 映射 `envehicleid`、`entime→startTime`、`extime→endTime` | API `selectZdataTrailFittingList`：`t.extime >= startTime`、`<= endTime`；`envehicleid` 完整 7–10 字符精确、否则 `LIKE '%...%'`；站点名 `LIKE`；`ORDER BY t.extime DESC`（`ZdataTrailFittingMapper.xml` L57-100） |

结论：**当前最新 schema 是“码值事实表 + 万级维表”模型，当前前端查询是“车牌自由文本 + 时间范围 + 路段/门架编码多选”**。事实表上唯一需要模糊检索的列是 `plate`；`section_name/management_center` 只在统一查询 API/展示 JOIN 中出现，不应反范式到 100M/日事实表上建名称 GIN。

---

## 3. 前端当前页面实际查询条件与后端字段（逐页证据）

### 3.1 收费流水页 `base/feerecords/index.vue`

**页面控件与默认值**（`car-monit-front-new/src/views/base/feerecords/index.vue`）：

- 车牌号：`el-input v-model="queryParams.vehicleplate"`，自由文本，placeholder“请输入车牌号”（L7）。
- 计费交易时间：`inApplyTime1`、`inApplyTime2`，`type=datetime`、`value-format="yyyy-MM-dd HH:mm:ss"`、`clearable=false`（L11-16）；默认 `inApplyTime1 = 当天 00:00:00`、`inApplyTime2 = 当前时间`（L401-402）；`doQuery` 校验 `inApplyTime1 + 6 个月 < inApplyTime2` 时提示“抓拍时间查询范围不能超过半年!”并中止（L517-523）。
- 路段：`el-select multiple v-model="queryParams.sectionCode"`，选项 `luduanTypeList` 来自 `sectionList({})`，label=`sectionName`、value=`sectionCode`（L25-29）；`@change="getLuduan"` 会重置 `type=2`、`code=[]` 并按 `tollGantryFwqList({type, sectionCode: sectionCode.join(",")})` 重新拉取门架选项（L381-390）。
- 路段右侧：`type` 下拉，`mapTypeList` 只有 `{id:2,title:"门架"}`；`code` 多选，选项来自 `mapTypeItemList`（label=`name`、value=`code`）（L30-40）。
- 分页：`pageNum`、`pageSize` 默认 10，由 `fetchList.listQuery` 维护。
- 页面**没有**管理中心/`orgName`、路段名称文本输入。

**实际请求**（`getList` L408-418 / `exportFn` L491-497）：

```text
GET /base/feerecords/list
  ?pageNum=1&pageSize=10
  &vehicleplate=<用户输入>
  &inApplyTime1=yyyy-MM-dd HH:mm:ss
  &inApplyTime2=yyyy-MM-dd HH:mm:ss
  &type=2
  &sectionCodeStr=<sectionCode.join(",") 或 null>
  &code=<code.join(",") 或 null>
  （query.sectionCode 被显式置 null；queryParams 中其余大量 null 字段在 TrafficApiClient.toQueryMap 中跳过）
```

**后端字段与链路**：

1. `car-monit-backend` `OdsLwzxsfsjFeeRecords01Controller.list(OdsLwzxsfsjFeeRecords01)`（`/base/feerecords/list`）：
   - 记录查询日志 `carQueryLogService.queryLog(..., "3", "1")`；
   - `sectionCodeStr` 去尾逗号，命中 `section_all` 时置空；
   - `TrafficQueryContract.normalizeDateTimeRange(inApplyTime1, inApplyTime2)`：空值默认最近 7 天，最大 365 天（前端另有 6 个月限制）；
   - `trafficApiClient.feePage(domain)` → API `/api/v1/internal/base/feerecords/list`。
2. API `OdsLwzxsfsjFeeRecords01Controller.list`：
   - 若 `queryEngineService.isEsActive()`：走 `TrafficListFacade.queryFee(q, pageNum, pageSize)`，实际使用字段：`inApplyTime1/inApplyTime2` → 时间范围；`vehicleplate` → `TrafficSearchRequest.plate`（完整 7–8 位 `term plate_norm`，部分 2–6 位 `match_phrase plate_norm.ngram`）；`sectionList/sectionCodeStr/sectioncode` → `sectioncode` terms；`codeList/code/gantryid` → `gantrycode` terms；`sectionname/gantryname/orgname` 等名称字段（当前页面不传）会先经 `DimensionCodeResolver` 解析为编码；排序 `transtime desc, big_id desc`。
   - 若未启用 ES：`listLegacy` → `selectOdsLwzxsfsjFeeRecords01List`，条件为 `t.plate = #{vehicleplate}`（精确，L372）、`t.transtime >= to_timestamp(inApplyTime1)`/`<= inApplyTime2`（L455-456）、`codeList` → `t.gantry_id` 子查询（L463-477）、`sectionList` → `t.gantry_id IN (SELECT g.gantry_id FROM dim_gantry g WHERE g.section_id IN (SELECT s.section_id FROM dim_section s WHERE s.section_code IN (...)))`（L478-487）、`ORDER BY t.transtime DESC`（L489）。
   - 列表 SELECT 使用 `selectOdsLwzxsfsjFeeRecords01ListVo`，不取 `fee_ext` 74 列；`opt2From` 仍 `LEFT JOIN fee_ext e` 以保留 `e.*` 过滤，无扩展条件时 PG 可消除该 JOIN（Mapper 注释 L266-270）。

**对 PG 搜索的直接含义**：前端 `vehicleplate` 是自由文本，但 legacy PG SQL 只做精确等值；ES 路径才支持部分车牌（≥2 字符）。若 ES 不可用而降级 PG，用户输入 `赣A`/`1234` 会返回 0 行。PG 模糊设计要补的正是这个缺口：全车牌/前缀走 B-tree，3–6 字符片段走 trgm，1–2 字符前缀/后缀走专用 B-tree 或 pg_bigm。

### 3.2 门架抓拍页 `base/snapshotflow/index.vue`

**页面控件与默认值**（`car-monit-front-new/src/views/base/snapshotflow/index.vue`）：

- 车牌号：`el-input v-model="queryParams.platenumber"`（L8）。
- 抓拍时间：`applyTime1`、`applyTime2`（L13-18），默认当天 00:00:00 至当前（L316-317），`doQuery` 限制 ≤6 个月（L432-437）。
- 路段：`sectionCode` 多选（L26-30），选项来自 `sectionList`，label=`sectionName`、value=`sectionCode`；`type` 只有 `2`=门架（L31-34）；`code` 多选（L36-40），由 `tollGantryFwqList({type, sectionCode})` 拉取。
- 页面**没有** `sectionName`/`orgName` 输入；虽然 `queryParams` 中定义了这些字段（L125-176），但模板未绑定。

**实际请求**（`getList` L323-333）：

```text
GET /base/snapshotflow/list
  ?pageNum=1&pageSize=10
  &platenumber=<用户输入>
  &applyTime1=yyyy-MM-dd HH:mm:ss
  &applyTime2=yyyy-MM-dd HH:mm:ss
  &type=2
  &sectionCodeStr=<sectionCode.join(",") 或 null>
  &code=<code.join(",") 或 null>
```

**后端字段与链路**：

1. `car-monit-backend` `OdsRtSzdnSnapshotFlowAddcodeController.list(OdsRtSzdnSnapshotFlowAddcode)`：
   - `normalizeSection` 去尾逗号、`section_all` 置空；
   - `TrafficQueryContract.normalizeDateTimeRange(applyTime1, applyTime2)`；
   - `trafficApiClient.snapshotPage(domain)` → API `/api/v1/internal/base/snapshotflow/list`。
2. API `OdsRtSzdnSnapshotFlowAddcodeController.list`：
   - ES 路径 `TrafficListFacade.querySnapshot(q)`：`platenumber` 完整/部分车牌规则同 fee；`applyTime1/2` → `snapshottime` 范围；`sectionList/sectionCodeStr/sectioncode` → `sectioncode` terms；`codeList/code/gantrycode` → `gantrycode` terms；另有 `roadcode/roadname/tollcode/tollname/orgcode/orgname` 字段可被统一查询传入（当前页面不传）；排序 `snapshottime desc, big_id desc`。
   - legacy 路径 `listLegacy` → `selectOdsRtSzdnSnapshotFlowAddcodeList`：`t.plate = #{platenumber}`（精确，L135）；`t.snapshottime >= to_timestamp(applyTime1)`/`<= applyTime2`（L151-152）；`codeList` → 单门架 `t.gantry_id = (SELECT gantry_id FROM dim_gantry WHERE gantry_code = #{codeList[0]})`，多门架 `IN`（L153-166）；`sectionList` → `(t.section_id IN (...) OR (t.section_id IS NULL AND dg.section_id IN (...)))`（L167-180）；`ORDER BY t.snapshottime DESC`（L181）。

**对 PG 搜索的直接含义**：与 fee 相同，前端车牌是自由文本、legacy PG 为精确等值；`sectionCodeStr`/`code` 都是编码多选，适合下推为 `section_id`/`gantry_id` 等值集合，不需要名称模糊。快照表本身有 `section_id`、`org_id`、`gantry_id`，路段条件可直接用 `t.section_id`（或 `COALESCE(t.section_id, dg.section_id)`），比 fee 少一层维表。

### 3.3 轨迹/拟合页（trail_fitting）

**先澄清**：当前前端仓库**没有**直接调用 `/base/fitting/list` 的页面；`trail_fitting` 数据通过车辆轨迹页查询，后端/API 的直查拟合入口 `ZdataTrailFittingController`（`/base/fitting/list`）当前无前端页面使用。实际页面有三处：

1. **车辆轨迹页 `manager/routeinfo/index.vue`（主入口，调用 `listByCarByTime`）**：
   - 控件：车牌号 `el-input v-model="carNoQuery"`（自由文本，L5）；通行时间 `applyTime1`、`applyTime2`（L7-12，无默认值，`clearable`）；分页 `pageNum`、`pageSize=10`。
   - 时间限制：开始日期 `disabledDate` 为 `> 今天-1天` 或 `< 今天-60天` 时禁用；结束日期在开始时间基础上不超过 31 天、不早于开始时间前 1 天、不晚于昨天（L113-118）。
   - 请求：`listByCarByTime({ carNo: carNoQuery, plateKey: carNoQuery, applyTime1, applyTime2, pageNum, pageSize: 10 })`（L135-140）。
   - 后端 `CarTrackInfoController.listByCarByTime(ZdataTrailTracks)`（L261-325）：`carNo` 为空时用 `plateKey` 兜底；`apiFirst()` 为 true 且 `carNo` 为空时直接返回空页；组装 `CarParaVO(carNo, applyTime1, applyTime2)` → `trafficApiClient.trailPage` → API `/api/v1/internal/base/sysutil/carTrackQueryByCarNo`。
   - API `SysUtilController.carTrackQueryByCarNo`：ES 路径 `TrafficListFacade.queryTrail(carNo, applyTime1, applyTime2, pageNum, pageSize)`；未传时间默认近 180 天；`TrafficTable.TRAIL.timeField = extime`，车牌完整 7–8 位 `term plate_norm`、部分 2–6 位 `match_phrase plate_norm.ngram`（最少 2 字符，配置 `minPlateFuzzyLength`）；按 `extime desc, cid desc` 排序；随后 `TrailPointLoader.load(cids, start, end)` 执行 `SELECT ... FROM jl_data01.zdata_trail_fitting WHERE extime >= ? AND extime <= ? AND cid IN (...)`（`TrailPointLoader.java` L56-59）。
   - legacy 路径 `carTrackQueryByCarNoLegacy` → `getHistoryTrail`（`ZdataTrailTracksMapper.xml` L97-137）：`FROM jl_data01.zdata_trail_fitting t`，条件 `t.plate = #{carNo}`（精确，L124）、`t.extime >= to_timestamp(applyTime1)`、`t.extime <= to_timestamp(applyTime2)`（L125-126），无 `entime` 条件。
2. **历史轨迹页 `manager/cartrackinfo/index-car.vue`（调用 `listByCarId`）**：
   - 控件：通行时间 `applyTime1/2`，默认近 3 个月（L239-240），`doQuery` 限制 ≤6 个月（L433-437）；`isCylx` 下拉（常用路线，未下发 API）；`carNo` 由父组件通过 `paras.carNo` 传入（L340）；分页 `pageNum/pageSize=10`。
   - 请求 `listByCarId(query)` → 后端 `CarTrackInfoController.listByCarId`：同样组装 `CarParaVO(carNo, applyTime1, applyTime2)` 走 `trailPage`；`isCylx` 不进入 `CarParaVO`，不参与当前 API 查询。
3. **可疑车历史轨迹页 `manager/suspicious/historicalTrajectory.vue`（调用 `listByCarId`）**：
   - 控件只有通行时间 `applyTime1/2`（L5-13），`carNo` 为组件 prop（L108-111、L205）；开始时间限制 60 天内且不能选今天，结束时间不超过开始时间 +31 天（L299-303）；`getList` 直接发 `listByCarId(query)`（L330-337）。

**直查拟合入口（当前无前端页面）**：`car-monit-backend` `ZdataTrailFittingController.list(ZdataTrailFitting)`（`/base/fitting/list`）→ `trafficApiClient.trailFittingPage`：只透传 `envehicleid`（trim）、`entime` → `startTime`、`extime` → `endTime`、`pageNum/pageSize`；API `/api/v1/internal/base/fitting/list` → `ZdataTrailFittingMapper.selectZdataTrailFittingList`：`t.extime >= startTime`、`<= endTime`，`envehicleid` 7–10 字符精确、否则 `LIKE '%...%'`，站点名称 `LIKE`，`ORDER BY t.extime DESC`（`ZdataTrailFittingMapper.xml` L57-100）。

**对 PG 搜索的直接含义**：

- 当前轨迹页面只有“车牌自由文本 + 时间范围”，没有路段/管理中心条件；车牌在 ES 路径支持完整/部分（≥2 字符），legacy SQL 为 `t.plate = #{carNo}` 精确。
- 所有轨迹读路径（ES、legacy、TrailPointLoader、直查 fitting）时间条件都落在 `extime`，而 v3 表分区键是 `entime`。**PG 侧轨迹搜索必须以 `entime` 范围裁剪月分区**；`extime` 仅用于排序/展示范围，否则会扫全部 `entime` 分区（与 2.4 的约束一致）。
- `ZdataTrailFittingMapper` 的直查入口支持短片段 `LIKE '%...%'`，是当前前端之外但真实存在的 PG 模糊路径；若启用它，需要 `plate` trgm GIN + `extime`/`entime` 过滤，且其 `LIKE` 没有 2 字符下限，1 字符也会打到 trgm（需在入口补最小长度校验）。

### 3.4 与统一模糊入口的边界

`UnifiedQueryService` / `QueryValidationService` 是通用接口（`/api/v1/unified/{ds}/list`），它支持 `sectionname/orgname/platenumber` 等模糊字段，且 ES 不可用时降级 PG `LIKE '%...%'` + `LIMIT 1000`。但当前三个前端页面**没有调用**这个通用接口，也没有传 `sectionname/orgname`；它们调用的是各自的 `/base/feerecords/list`、`/base/snapshotflow/list`、`/manager/cartrackinfo/listByCarByTime|listByCarId`。因此：

- 当前页面的 PG 搜索设计只需覆盖 `plate` 模糊 + `transtime/snapshottime/entime` 范围 + `section_id/gantry_id` 编码集合；
- `sectionname/orgname` 模糊属于统一接口/未来扩展，走“名称 → 维表编码”或 ES，不建议在事实表建名称 GIN；
- 当前页面在 legacy PG 路径下部分车牌会返回 0（精确等值），若要求“ES 降级后页面仍能按部分车牌查询”，PG 侧必须补车牌模糊索引与查询改写，这是本设计要解决的实际缺口。

---

## 4. 扩展逐项评估（含实机证据）

### 4.1 本地实测基线（PG16.16，500,000 行，heap 52MB）

样本：8 个省简称 × 8 个字母 × 5 位数字车牌（如 `赣A12345`）、8 个路段名（如 `昌九高速九江段`）、8 个管理中心名（如 `吉安东管理中心`）。原始输出：`evidence/setup.out`、`evidence/queries.out`、`evidence/queries2.out`、`evidence/bigm.out`、`evidence/write_bench.out`、`evidence/spike_bench.out`、`evidence/part_test.out`、`evidence/extra_test.out`。

> 说明：名称列仅用于验证扩展在中文低基数字段上的通用行为（统一查询 API 未来可能传 `sectionname/orgname`）；**当前 `feerecords/snapshotflow/轨迹` 三个页面实际只对 `plate` 做自由文本查询**，路段/管理中心是编码下拉或结果展示，因此下文结论以 `plate` 为主，名称结论仅作扩展评估参考。

| 索引（500k 行） | 体积 |
|---|---:|
| `t_trgm_sep` 三个独立 GIN：plate 16MB / section 5.1MB / center 4.2MB | 合计约 25MB（约 0.48× heap） |
| `t_combo` 5 列组合 GIN（section_id, center_id, plate/section/center trgm） | 30MB |
| `t_bigm` 三个独立 GIN：plate 8.8MB / section 4.9MB / center 4.1MB | 合计约 17.9MB |
| B-tree `(plate text_pattern_ops, 时间列)`（样本列 `pay_time`，对应真实 `transtime`/`snapshottime`/`entime`） | 19MB |

> 注意：短且重复的中文字段上，trgm GIN 实测约 0.48× heap，并非固定“2–5× heap”；长文本/高唯一值时才会接近 2–5×。不能凭经验公式，必须在生产样本上量。

### 4.2 A. pg_trgm：**用（条件使用）**

**适用**：`plate` 的 3–6 字符任意子串（如 `%1234%`、`%A12%`）；对长中文文本只有“≥3 个连续字符”的包含式模糊才有效。

**实测证据**：

| 查询（500k 行） | 计划/结果 | 耗时 | 结论 |
|---|---|---:|---|
| `plate LIKE '%赣A1%'`（3 字符） | `Bitmap Index Scan on ix_sep_plate`，783 行 | 0.47–0.54ms | 有效 |
| `plate LIKE '%1234%'`（4 字符） | 同上，100 行 | 0.156ms | 有效 |
| `plate LIKE '%赣A%'`（2 字符），顺序扫描 | Parallel Seq Scan，7812 行 | 32.35ms | 正确 |
| 同上，强制 GIN | `Bitmap Index Scan` 返回 **500,000** 行 + `Rows Removed by Index Recheck: 492,188`，7812 行 | 137–147ms | **退化**：全索引扫描+全量 recheck，比顺序扫描更慢；结果仍正确（7812） |
| `plate LIKE '%赣%'`（1 字符），顺序扫描 | Parallel Seq Scan，62500 行 | 30.7ms | 正确 |
| 同上，强制 GIN | 返回 500,000 行 + recheck 437,500，62500 行 | 141ms | **退化** |
| `plate LIKE '赣A%'` + 1 天时间，B-tree | `Index Only Scan using ix_btree_plate_time`，42 buffers，1350 行 | 0.639ms | 前缀应走 B-tree |
| 同上，trgm GIN | Bitmap Heap Scan，6698 buffers，1350 行 | 7.356ms | GIN 多读约 160× 页 |
| `right(plate,4) = '1234'` + 时间，B-tree | `Bitmap Index Scan on ix_btree_tail`，43 行 | 0.220ms | 后 4 位走表达式 B-tree |
| 多条件组合 GIN | 单次 `Bitmap Index Scan on ix_combo_gin` 覆盖 `section_id/center_id/plate/section_name/center_name` 全部条件 | 21 行 / 22ms（707 buffers） | 能收束为单索引扫描；但低基数等值列（8 个取值）posting list 很长，见下 |

**写放大实测**（3000 行单行自动提交；`w_none` 无索引、`w_btree` 单 B-tree、`w_trgm4/64` 5 列组合 GIN 默认/64MB pending、`w_bigm` 单 plate GIN）：

| 表 | WAL B/行 | 单行 p50 | p99 | max | 总大小 | 索引大小 |
|---|---:|---:|---:|---:|---:|---:|
| 无二级索引 | 176.7 | 0.307ms | 1.137ms | 3.066ms | 352kB | 0 |
| B-tree | 277.7（1.57×） | 0.789ms | 1.189ms | 16.3ms | 520kB | 168kB |
| 组合 trgm GIN（默认 4MB） | 729.8（4.13×） | 0.788ms | 1.192ms | 6.2ms | 1872kB | 1520kB |
| 组合 trgm GIN（64MB） | 729.7 | 0.788ms | 1.196ms | 6.7ms | 1872kB | 1520kB |
| pg_bigm 单 plate GIN | 449.7（2.55×） | 0.789ms | 1.191ms | 2.0ms | 840kB | 488kB |

批量 500 行/事务（10,000 行）：无索引 1.30MB WAL / 0.064s；B-tree 2.30MB / 0.087s；trgm(4MB) 7.66MB / 0.142s；trgm(64MB) 6.58MB / 0.123s；pg_bigm 3.91MB / 0.096s。

**pending list 与写入尖刺**（20,000 行单行提交）：

| 配置 | p50 | p99 | p99.9 | max | >20ms 语句数 | 查询 pending 清理前→后 |
|---|---:|---:|---:|---:|---:|---:|
| 默认 4MB | 0.788ms | 1.193ms | 1.855ms | **33.621ms** | **4** | 2.125ms → 1.532ms |
| 64MB | 0.789ms | 1.193ms | 1.960ms | **18.691ms** | **0** | 2.392ms → 1.698ms |

**fastupdate=off 对照**：WAL 9,551.7 B/行（约 13× 于 fastupdate=on 的 730 B/行），max 18.7ms。说明把 `fastupdate=off` 当“消除尖刺开关”会显著放大 WAL，不适合作为常规降级开关。

**结论**：
- pg_trgm **只对 ≥3 字符的包含式模糊有效**；1–2 字符会退化成全索引扫描+recheck，比顺序扫描更慢。必须在前端/网关层限制或路由：1–2 字符走前缀/后缀 B-tree（如 `plate LIKE '赣A%'`、`right(plate,4)`）或 pg_bigm，不能送 trgm。
- 3–6 字符短车牌片段是当前页面的真实输入（`vehicleplate`/`platenumber`/`carNo` 是自由文本，ES 路径部分车牌 ≥2 字符走 ngram；`QueryValidationService` 把 2–6 位车牌判为模糊）；因此 pg_trgm 对 `plate` 有明确价值，但只应作用在**热分区**，且当前三页面只需**单列 `plate gin_trgm_ops`**（不是每字段一个；组合 GIN 仅统一查询 API 同时传名称时再评估）。
- 组合 GIN 的等值前导列必须选**高选择性**列（如 `gantry_id`/`section_id` 如果取值足够多）；实测把 8 个取值的 `section_id/center_id` 放进 GIN，会让 21 行查询读 707 个缓冲页、22ms，比单列 center GIN 的 12 页/14ms 更差。当前页面的 `sectionCodeStr`/`code` 是编码集合，应走 B-tree `(gantry_id, time)`/`(section_id, time)` 或下推，不要放进 GIN。
- `work_mem` 不是 GIN 短模式的解药：64kB 时出现 `lossy=5693` 页（72.9ms），调到 16MB 后 bitmap 精确（exact=6671）但耗时 139ms；`work_mem` 只影响位图是否 lossy、排序/哈希是否落盘，不能修复 1–2 字符语义退化。
- `gin_pending_list_limit` 默认 4MB 在 100M/日写入下会频繁 flush；实测 64MB 把 20k 单行写入的 max 从 33.6ms 降到 18.7ms、>20ms 语句从 4 降到 0。应按索引设置 `WITH (gin_pending_list_limit = 65536)`，并监控 pending list 对查询的额外扫描（清理前查询慢 0.4–0.7ms）。

### 4.3 B. pg_bigm：**条件使用（仅在 1–2 字任意子串是硬需求且目标库可维护该扩展时）**

**实测证据**（同 500k 样本）：

| 查询 | pg_bigm | pg_trgm | 结论 |
|---|---:|---:|---|
| 1 字符 `plate LIKE '%赣%'` | Bitmap Index Scan，15.6ms，62500 行（exact） | 强制 GIN 141ms（全扫+recheck） | pg_bigm 可索引 1 字符 |
| 2 字符 `plate LIKE '%赣A%'` | Bitmap Index Scan，3.97ms，7812 行（exact） | 强制 GIN 137ms；顺序扫描 32ms | **2 字符优势成立**（约 8–34×） |
| 3 字符 `plate LIKE '%赣A1%'` | 0.78ms | 0.47ms | trgm 略快 |
| `plate ILIKE '%赣a%'` | Seq Scan 910ms（索引不生效） | pg_trgm 支持 ILIKE | pg_bigm 不支持 ILIKE |
| `plate ~ '赣A'` | Seq Scan 111ms | pg_trgm 支持 regex | pg_bigm 不支持 regex |
| 索引体积（500k） | plate 8.8MB / section 4.9MB / center 4.1MB | plate 16MB / section 5.1MB / center 4.2MB | 短字段 bigm 更小 |

**边界与限制**（`pg_bigm` 官方 README/`docs/pg_bigm_en.md`）：
- 2-gram、仅 GIN、仅支持 `LIKE`（不支持 `ILIKE`/`~`/`~*`）；1–2 字符快；非字母语言（中文）支持。
- 单列值上限 **107,374,180 Bytes（约 102MB）**（pg_trgm 约 228MB）。对 `plate varchar(16)`、`section_name varchar(128)`、`org_name varchar(128)` 完全不构成限制；对长文本/大 JSON 字段会成为硬限制。
- 可与 pg_trgm 1.1+ 共存，但**不建议在 100M/日主表上同时建 pg_trgm 和 pg_bigm 两套 GIN**（写放大翻倍）。
- 可用性：不是 PostgreSQL core contrib，本次在 PG16 源码编译成功；目标 openGauss 7 是否支持需实测确认。

**结论**：
- 对 `plate` 字段，如果“任意 2 字子串”是高频核心查询，pg_bigm 相对 pg_trgm 的 1–2 字符优势**成立且明显**；但更优先的做法是识别查询形态：车牌 1–2 字大多其实是**前缀**（省简称/省+字母，如 `赣A`）或**后 2 位**，前者用 `(plate text_pattern_ops, transtime/snapshottime/entime)` B-tree（实测 0.64ms、42 buffers），后者可用生成列/表达式 B-tree；只有“中间任意 2 字”才需要 pg_bigm。
- 若选用 pg_bigm：所有车牌写入统一大写、查询只用 `LIKE`（不用 ILIKE）；它应作为**唯一**的模糊 GIN 取代 pg_trgm，而不是并存；同时确认目标库可安装、可升级、备份/恢复与只读副本都能加载该扩展。
- 对 `section_name`/`org_name`：中文无大小写问题，但值来自万级维表，模糊应下推维表；在事实表上建 pg_bigm 没有必要。

### 4.4 C. pg_search（ParadeDB）：**主表不用；只读副本/异步查询层条件使用**

**判断依据**：

1. **BM25 价值**：当前收费/抓拍/轨迹列表是“时间范围 + 过滤条件 + 按时间倒序 + LIMIT”，不是按相关性排序。`UnifiedQueryService`/Mapper 的排序是 `order by t.transtime desc` / `t.extime desc`；BM25 的 `pdb.score` 排序只在“按相关度 Top-N”时才产生价值，且会破坏时间倒序语义。若业务只按时间倒序，pg_search 的 BM25 能力用不上，却要付索引写入成本。
2. **写入吞吐量级**：给定 SuperScan 数据：306M 行 / 283GB，持续 670 rows/s，BM25 延迟 400ms。场景是 100M/日 = **1,157 rows/s 平均值**（峰值更高），已是 SuperScan 持续写入的 1.7×；而 306M 行只相当于本场景 **3.06 天**数据，3 年保留是 **1,095 亿行**（100M × 365 × 3）。把 BM25 索引放在 100M/日主写路径上，写入余量、WAL、vacuum、索引构建/合并都不可接受。
3. **分区限制**（ParadeDB 官方文档 `docs/reference/indexing/partition-by.mdx`）：`partition_by` 仍是 Beta；索引分区边界在 `CREATE INDEX/REINDEX` 时建立，**新写入不会自动重平衡**，写入累积后查询性能会下降，需要 `REINDEX` 恢复；跨分区的查询/召回有边界。ParadeDB 的 JOIN pushdown 要求所有参与表都有 pg_search 索引且带 LIMIT，主表 + 维表 + 分区表组合会显著增加约束。跨分区 OR/JOIN 和 key_field 在分区间不唯一会导致匹配串扰；若使用，必须：
   - `key_field` 用全局唯一 ID（本仓 `big_id` 雪花 ID / 轨迹 `cid`），不能只用分区内局部序号；
   - 查询必须带 `transtime`/`snapshottime`/`entime` 范围裁剪到单分区；跨分区用 `UNION ALL` 按分区合并，避免跨分区 OR/JOIN；
   - 或把 pg_search 建在**非分区的只读副本/独立搜索表**上，由 CDC/Outbox 异步同步，不放在主写路径。
4. **目标库兼容性**：ADR-058 目标库是 openGauss 7 分布式；pg_search 是 PostgreSQL 扩展（Rust 自定义访问方法），在 openGauss 7 上的可移植性未验证，不能作为主库方案。

**结论**：pg_search 适合作为**独立只读搜索层**（与当前 ES 7 天热模糊层同角色），仅在“需要 BM25 相关性排序/复杂全文检索”且“可接受异步同步延迟”时条件使用；**不要在主流水表上直接建 pg_search 索引承担 100M/日写入**。如果只是时间倒序 + 过滤，用 PostgreSQL 原生 B-tree/BRIN + 热分区 trgm（或 pg_bigm）即可，或沿用现有 ES/StarRocks/Trino 三级路由。

### 4.5 D. zhparser：**主表不用；仅可选用于小维表/长中文描述的整词检索**

**判断依据**：
- zhparser 基于 SCWS 做**中文分词**，产出词位（lexeme），面向 `tsvector/tsquery` 全文检索；它不是子串匹配。`section_name LIKE '%九高%'`（跨词/不完整片段）或车牌这种短字符串不适用；只有“完整词项”且查询按相同分词器切词时有效。
- 业务专有名词（路段简称、管理中心名）依赖 SCWS 词典覆盖；`zhparser.extra_dicts` 需要自定义词典并重启/重载后端连接才生效（官方 README）；未登录词会切成单字，噪声大。维护词典是长期成本。
- 写入侧需对每行计算 `to_tsvector`（中文分词 CPU）+ 存储 tsvector + GIN，100M/日写放大与 CPU 开销明显；对 `plate` 完全无收益。
- 当前 schema 的 `section_name`/`org_name` 在万级维表（`dim_section`/`dim_org`），且前端路段是下拉选码、不是自由文本；按 ADR-030“维度名称模糊不检索名称，先查码表得编码”，不需要在事实表上做分词。
- 若未来有“长文本描述按词检索”的独立需求（例如稽核备注、工单描述），可在小表/只读副本上条件启用 zhparser，配自定义词典，不替代 pg_trgm/pg_bigm 的子串模糊。

### 4.6 决策汇总

| 扩展 | 结论 | 用于哪个字段/场景 | 关键原因（证据） |
|---|---|---|---|
| **pg_trgm** | **用（条件）** | 当前页面唯一需要：`vehicleplate`/`platenumber`/`carNo` 的 3–6 字符任意子串；热分区；单列/单组合 GIN | 3 字符 0.47ms vs 顺序 32ms；1–2 字符退化 137–141ms；写 WAL 4.13×；2 亿 trail GIN 构建 382s |
| **pg_bigm** | **条件使用** | 仅当 1–2 字任意子串是硬需求，且目标库可维护扩展；应替代而非并存 pg_trgm | 2 字符 3.97ms vs trgm 137ms；1 字符 15.6ms vs 141ms；仅 LIKE、102MB 限制、非 core contrib |
| **pg_search** | **主表不用；只读层条件使用** | 需要 BM25 相关性/复杂全文时，建在只读副本/异步搜索表 | 列表按时间倒序非相关度；SuperScan 670 rows/s < 100M/日 1157 rows/s 均值；分区 Beta/不自动重平衡；openGauss 目标库兼容性未验证 |
| **zhparser** | **主表不用；小表可选** | 小维表/长中文描述整词检索 | 词级 FTS 非子串；词典覆盖与自定义词典维护；写入 to_tsvector CPU/存储成本；当前页面路段/管理中心是编码下拉，根本不传名称 |

---

## 5. 基于最新结构的架构设计

### 5.1 总体原则

1. **按当前页面真实条件设计**：三个页面实际只传“车牌自由文本 + 时间范围 + 路段/门架编码多选”，不传 `section_name/management_center`。路段 `sectionCode` 多选在 API 中已转成 `sectionList` 并下推为 `gantry_id`/`section_id` 等值集合（fee 经 `dim_gantry → dim_section`，snapshot 直接 `t.section_id`/`dg.section_id`）；门架 `code` 多选转成 `codeList` 下推为 `gantry_id` 等值。因此当前页面的 PG 侧不需要名称模糊索引，也不需要把名称反范式到事实表。
2. **事实表只保留必要的模糊索引**：`plate` 是当前页面唯一值得在 100M/日事实表上建 trgm/pg_bigm 的列（前端 `vehicleplate`/`platenumber`/`carNo` 都是自由文本，而 legacy PG SQL 只做精确等值，ES 降级后部分车牌会查不到）。`section_name/management_center` 只存在于统一查询 API/展示 JOIN，若未来要支持名称模糊，走 `dim_section/dim_org/dim_toll/dim_road` 万级维表解析编码（可选小 GIN），不要反范式到事实表。
3. **热分区建 GIN，冷分区不建**：按项目既有保留/路由口径（ADR-024/030），在线热窗（3–7 天，按业务秒级要求可放宽到 7–30 天）保留 GIN；更早月份保留 BRIN/B-tree，仅支持精确/码值过滤；包含式模糊走异步/离线（StarRocks/Trino/ES）并显式返回 `degrade=true`。3 年保留用月度分区管理，但**不是 36 个月都带 GIN**。
4. **`fee_ext` 不进入搜索**：搜索主表命中 `big_id` 后按需回查 `fee_ext`；列表/导出不 JOIN 75 列扩展表（现有 Mapper 已如此设计）。
5. **时间范围强制 + 分区裁剪**：所有查询必须带 `transtime`（fee）/`snapshottime`（snapshot）/`entime`（trail v3）范围；轨迹 v3 不能只带 `extime`，否则 `entime` 月分区无法裁剪。

### 5.2 规模与分区建议（按 100M/日、3 年）

- 100M/日 × 1,095 天 = **1,095 亿行**；月度分区单分区约 **30–31 亿行**。
- 仓库实测 2 亿行 `trail_fitting`：heap 94GB + 索引 73GB = 167GB（7 分区）；按此量级线性外推，100M/日单日 heap 约 47GB，3 年 heap 已数十 TB，任何“每分区 3–5 棵 GIN”的全量保留都不现实。
- 本地实测：组合 trgm GIN 索引约 0.5KB/行（短字段样本）→ 100M/日约 **50GB/日**仅 GIN 索引；WAL 约 730B/行 → **73GB/日**（含 GIN 写入放大）。因此：
  - 月度分区作为保留/归档边界（3 年 36 个分区，可管理）；
  - 热月内建议按日二级分区（或至少保证查询窗口 ≤7 天）避免单分区 3B 行 GIN 扫描/构建；
  - 热分区（当月 + 上月，或最近 7–30 天）保留 GIN；历史月只保留 BRIN `(time) WITH (pages_per_range=32)` + 码值/时间 B-tree；
  - 更冷数据按现有架构迁 StarRocks/Trino/对象存储，保留 3 年但不参与在线 PG 模糊。

### 5.3 索引 DDL（按最新表名与列）

> 说明：PostgreSQL 16 实测 **分区父表不支持 `CREATE INDEX CONCURRENTLY`**（报错 `cannot create index on partitioned table "t_part" concurrently`）；正确做法是逐 leaf 分区 `CREATE INDEX CONCURRENTLY`，再在父表执行同定义 `CREATE INDEX` 自动挂载（实测 2 个子索引均 `indisvalid=t`）或 `ALTER INDEX parent ATTACH PARTITION child`。`REINDEX INDEX CONCURRENTLY` 在 PG16 分区父索引上实测成功。

#### 5.3.1 维表（可选，仅统一查询 API 传名称时需要；当前三页面走编码下拉，可不建）

```sql
-- 当前 feerecords/snapshotflow/轨迹页面只传 sectionCode/code 编码，不传名称；
-- 以下仅用于 /api/v1/unified/{ds}/list 等传 sectionname/orgname/tollname/roadname 的入口。
CREATE EXTENSION IF NOT EXISTS pg_trgm;
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_dim_section_name_trgm
  ON jl_data01.dim_section USING gin (section_name gin_trgm_ops);
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_dim_org_name_trgm
  ON jl_data01.dim_org USING gin (org_name gin_trgm_ops);
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_dim_toll_name_trgm
  ON jl_data01.dim_toll USING gin (toll_name gin_trgm_ops);
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_dim_road_name_trgm
  ON jl_data01.dim_road USING gin (road_name gin_trgm_ops);
```

#### 5.3.2 收费流水热分区（以 `fee_records_01_p202612` 为例，按 `transtime` 月分区）

```sql
-- 1) 时间/码值 B-tree：等值列在前，时间在后；倒序查询走 Index Scan Backward
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_fee_202612_gantry_time
  ON jl_data01.ods_lwzxsfsj_fee_records_01_p202612
  USING btree (gantry_id, transtime)
  INCLUDE (plate_color, trade_type, trans_type, vehicle_class, vehicle_type);
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_fee_202612_plate_time
  ON jl_data01.ods_lwzxsfsj_fee_records_01_p202612
  USING btree (plate text_pattern_ops, transtime);
-- 2) 时间 BRIN：极低写入成本，覆盖分区内时间范围过滤
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_fee_202612_time_brin
  ON jl_data01.ods_lwzxsfsj_fee_records_01_p202612
  USING brin (transtime) WITH (pages_per_range = 32);
-- 3) 唯一约束（保持现有 cid 唯一口径；若分区表唯一索引需包含分区键，按分区表规则调整）
CREATE UNIQUE INDEX CONCURRENTLY IF NOT EXISTS uq_fee_202612_cid
  ON jl_data01.ods_lwzxsfsj_fee_records_01_p202612 (cid) WHERE cid IS NOT NULL;

-- 4) 当前页面方案：只对 plate 建一个 trgm GIN（sectionCode/code 走编码下推，不建名称 GIN）
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_fee_202612_plate_trgm
  ON jl_data01.ods_lwzxsfsj_fee_records_01_p202612
  USING gin (plate gin_trgm_ops)
  WITH (gin_pending_list_limit = 65536);

-- 5) 非当前页面路径：仅当未来统一查询 API 要求“名称也在事实表上直接模糊”时才考虑；
--    需先把 section_name/org_name 反范式到主表，成本与写放大显著增加，当前三页面不触发：
--    CREATE EXTENSION IF NOT EXISTS btree_gin;
--    CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_fee_202612_fuzzy_gin
--      ON jl_data01.ods_lwzxsfsj_fee_records_01_p202612
--      USING gin (
--        gantry_id,                       -- btree_gin 等值列前导（高选择性）
--        plate gin_trgm_ops,              -- 3–6 字符任意子串
--        section_name gin_trgm_ops,       -- 反范式列
--        org_name gin_trgm_ops            -- 反范式列
--      ) WITH (gin_pending_list_limit = 65536);
```

挂载父表（父表同定义，PG 自动 attach 已建子索引）：

```sql
CREATE INDEX IF NOT EXISTS ix_fee_plate_time
  ON jl_data01.ods_lwzxsfsj_fee_records_01
  USING btree (plate text_pattern_ops, transtime);
CREATE INDEX IF NOT EXISTS ix_fee_plate_trgm
  ON jl_data01.ods_lwzxsfsj_fee_records_01
  USING gin (plate gin_trgm_ops)
  WITH (gin_pending_list_limit = 65536);
```

#### 5.3.3 门架抓拍热分区（以 `snapshotflow_p202612` 为例，按 `snapshottime` 月分区）

```sql
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_snap_202612_plate_time
  ON jl_data01.ods_rt_szdn_snapshot_flow_addcode_p202612
  USING btree (plate text_pattern_ops, snapshottime);
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_snap_202612_section_time
  ON jl_data01.ods_rt_szdn_snapshot_flow_addcode_p202612
  USING btree (section_id, snapshottime)
  INCLUDE (plate_color, car_type);
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_snap_202612_org_time
  ON jl_data01.ods_rt_szdn_snapshot_flow_addcode_p202612
  USING btree (org_id, snapshottime);
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_snap_202612_time_brin
  ON jl_data01.ods_rt_szdn_snapshot_flow_addcode_p202612
  USING brin (snapshottime) WITH (pages_per_range = 32);
-- 当前页面只需 platenumber 的 plate 模糊；sectionCode/code 走 section_id/gantry_id 下推
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_snap_202612_plate_trgm
  ON jl_data01.ods_rt_szdn_snapshot_flow_addcode_p202612
  USING gin (plate gin_trgm_ops)
  WITH (gin_pending_list_limit = 65536);
-- 非当前页面路径（当前页面只有 platenumber 车牌 + sectionCode/code 编码，不传 section_name/org_name）：
-- 若未来统一查询 API 要求直接名称模糊，再按方案 B 反范式后建：
-- CREATE INDEX ... USING gin (gantry_id, plate gin_trgm_ops, section_name gin_trgm_ops, org_name gin_trgm_ops) WITH (gin_pending_list_limit = 65536);
```

#### 5.3.4 轨迹 v3 热分区（按 `entime` 月分区，当前表名 `zdata_trail_fitting`）

```sql
-- v3 分区键是 entime；查询必须带 entime 范围才能裁剪；排序/过滤 extime 时保留 extime 索引
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_trail_202612_plate_entime
  ON jl_data01.zdata_trail_fitting_p202612
  USING btree (plate text_pattern_ops, entime);
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_trail_202612_plate_extime
  ON jl_data01.zdata_trail_fitting_p202612
  USING btree (plate, extime);
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_trail_202612_extime
  ON jl_data01.zdata_trail_fitting_p202612
  USING btree (extime);
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_trail_202612_entime_brin
  ON jl_data01.zdata_trail_fitting_p202612
  USING brin (entime) WITH (pages_per_range = 32);
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_trail_202612_plate_trgm
  ON jl_data01.zdata_trail_fitting_p202612
  USING gin (plate gin_trgm_ops)
  WITH (gin_pending_list_limit = 65536);
-- 注意：PK (cid, entime) 已含 entime；cid 单列索引 ix_trail_v3_cid 由 07 脚本维护
```

#### 5.3.5 若选用 pg_bigm（替代 pg_trgm，不并存）

```sql
CREATE EXTENSION IF NOT EXISTS pg_bigm;
-- 仅热分区、仅 plate；写入/查询统一大写，查询只用 LIKE
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_fee_202612_plate_bigm
  ON jl_data01.ods_lwzxsfsj_fee_records_01_p202612
  USING gin (plate gin_bigm_ops)
  WITH (gin_pending_list_limit = 65536);
```

### 5.4 关键参数（每个参数说明解决什么、不解决什么）

| 参数 | 建议值 | 作用/证据边界 |
|---|---|---|
| `gin_pending_list_limit`（按 GIN 索引） | **64MB（65536 kB）**，热分区按写入压力可到 128MB | 降低默认 4MB 下 pending list flush 频率。实测 20k 单行：max 33.6ms→18.7ms，>20ms 语句 4→0；不是全局参数；设太小会尖刺，设太大查询扫 pending list 更慢（实测清理前慢 0.4–0.7ms），需按写入 QPS 压测调。语法实测有效：`WITH (gin_pending_list_limit = 65536)`、`ALTER INDEX ... SET`、`reloptions` 可见。 |
| `maintenance_work_mem` | 每构建连接 **512MB–1GB**；并发 **3** 个 leaf 构建 | 只影响建索引/REINDEX，不是运行时查询参数。仓库 2 亿 trail 实测：并发 3×512MB 稳定、GIN 382.57s；并发 4 无额外收益；1GB 无额外收益；7GB 容器父表串行 1GB 曾 OOM。3B 行/月分区必须分 leaf/子分区并发建后 attach。 |
| `work_mem` | 会话/查询级 **16–32MB**（按并发调）；不要期望它修复短模式 | 解决：Bitmap 内存不足导致 `lossy` 页（实测 64kB 出现 lossy=5693，16MB 精确 exact=6671）；排序/哈希落盘。**不解决**：1–2 字符 trgm 退化（GIN 返回全量+recheck，调大 work_mem 反而更慢：72.9ms→139ms）。查询模板用 B-tree 满足 `ORDER BY time DESC LIMIT` 时不产生大排序。 |
| `random_page_cost` / `effective_io_concurrency` | SSD：`random_page_cost=1.1`，`effective_io_concurrency=200` | 让规划器在 SSD 上愿意走索引/位图而非顺序扫描；需结合 `seq_page_cost=1.0`。不是“调参解决慢查询”的替代品。 |
| `autovacuum` | 保持开启；按表设置 insert/analyze 阈值；热分区低峰 `VACUUM (ANALYZE)`；旧分区 `VACUUM (FREEZE)` | GIN pending list 需要 VACUUM/`gin_clean_pending_list` 清理；仓库 2 亿表全量 VACUUM 702s 被取消，改用 COPY FREEZE + ANALYZE；不能关 autovacuum。 |
| `max_parallel_maintenance_workers` | 2–3（与并发构建匹配） | 建索引并行度；仓库实测 GIN 单 worker、3 连接并发最稳。 |

### 5.5 查询模板（按前端当前页面字段与后端字段）

> 约定：以下入参名直接对应前端 `queryParams` / 后端 DTO 字段（见 §3）。车牌入库统一大写；若历史数据混合大小写，则索引和查询统一用 `upper(plate)`，不能一边建 `plate` 索引一边查 `upper(plate)`。用户输入中的 `%`、`_`、`\` 必须转义并 `ESCAPE '\'`；参数绑定由应用拼好完整 pattern 传入（如 `$6 = '%123%'`），避免 generic plan 无法提取 trigram。车牌按输入形态分流（**不要用 `plate = $1 OR plate LIKE $2` 的 OR 写法**）：
> - 完整车牌（7–8 位，如 `赣A12345`）：`t.plate = $plate`；
> - 前缀（1–2 位省/省+字母，如 `赣A`）：`t.plate LIKE '赣A%'`，走 `(plate text_pattern_ops, time)` B-tree；
> - 3–6 位任意子串（如 `1234`/`A123`）：`t.plate LIKE '%1234%'`，走热分区 `plate gin_trgm_ops`；
> - 1–2 位非前缀子串：不送 trgm（实测退化），走后 4 位表达式 B-tree（`right(plate,4)`）或 pg_bigm；仍不满足则在前端提示至少 2/3 位。

#### 模板 1：收费流水页（`feerecords/index.vue`：`vehicleplate` + `inApplyTime1/2` + `sectionCodeStr` + `code`）

```sql
-- 前端字段 -> 绑定变量：
--   vehicleplate  -> $3（完整车牌）/ $6（LIKE pattern，应用按输入长度分流）
--   inApplyTime1/2 -> $1 / $2（前端默认当天 00:00~now；后端空值默认近7天、最大365天；前端限制≤6个月）
--   sectionCodeStr -> 拆成 section_code[] -> $4
--   code          -> 拆成 gantry_code[]  -> $5
--   pageNum/pageSize -> $7 / $8（TrafficQueryContract: pageSize<=100, pageNum*pageSize<=10000）
SELECT t.big_id, t.transtime, t.plate, t.gantry_id, t.fee, t.pay_fee
FROM jl_data01.ods_lwzxsfsj_fee_records_01 t
WHERE t.transtime >= $1::timestamp
  AND t.transtime <= $2::timestamp
  -- sectionCodeStr 下推：fee 表无 section_id，经 dim_gantry -> dim_section 折成 gantry_id
  AND (cardinality($4::text[]) = 0 OR t.gantry_id IN (
        SELECT g.gantry_id FROM jl_data01.dim_gantry g
        WHERE g.section_id IN (
          SELECT s.section_id FROM jl_data01.dim_section s WHERE s.section_code = ANY($4)
        )))
  -- code 下推：门架编码多选 -> gantry_id 集合
  AND (cardinality($5::text[]) = 0 OR t.gantry_id IN (
        SELECT g.gantry_id FROM jl_data01.dim_gantry g WHERE g.gantry_code = ANY($5)))
  -- 车牌按输入形态选一条（完整用 =，前缀用 '赣A%'，3–6 子串用 '%...%'）
  AND t.plate LIKE $6 ESCAPE '\'
ORDER BY t.transtime DESC
LIMIT $7 OFFSET $8;
```

说明：当前 API `listLegacy` 的 `sectionCodeStr`/`code` 下推与上述等价（fee mapper L463-487）；`type=2` 在当前 SQL 中不参与过滤（`code` 已限定为门架选项）。实测该 `section`/`gantry_id` 下推把 50M 导出从 277.0s 降到 0.097s（`docs/flink/57` §3.3）。

#### 模板 2：门架抓拍页（`snapshotflow/index.vue`：`platenumber` + `applyTime1/2` + `sectionCodeStr` + `code`）

```sql
-- 前端字段 -> 绑定变量：
--   platenumber   -> $3（完整车牌）/ $6（LIKE pattern）
--   applyTime1/2  -> $1 / $2（前端默认当天 00:00~now，限制≤6个月；后端默认近7天、最大365天）
--   sectionCodeStr -> $4（section_code[]）
--   code          -> $5（gantry_code[]）
SELECT t.big_id, t.snapshottime, t.plate, t.section_id, t.gantry_id
FROM jl_data01.ods_rt_szdn_snapshot_flow_addcode t
LEFT JOIN jl_data01.dim_gantry dg ON dg.gantry_id = t.gantry_id
WHERE t.snapshottime >= $1::timestamp
  AND t.snapshottime <= $2::timestamp
  -- 与 API mapper 等价：COALESCE(t.section_id, dg.section_id) 命中路段
  AND (cardinality($4::text[]) = 0 OR t.section_id IN (
        SELECT s.section_id FROM jl_data01.dim_section s WHERE s.section_code = ANY($4))
       OR (t.section_id IS NULL AND dg.section_id IN (
        SELECT s.section_id FROM jl_data01.dim_section s WHERE s.section_code = ANY($4))))
  AND (cardinality($5::text[]) = 0 OR t.gantry_id IN (
        SELECT g.gantry_id FROM jl_data01.dim_gantry g WHERE g.gantry_code = ANY($5)))
  AND t.plate LIKE $6 ESCAPE '\'
ORDER BY t.snapshottime DESC
LIMIT $7 OFFSET $8;
```

说明：当前页面没有 `sectionName/orgName` 条件；若统一查询 API 传 `orgname`，snapshot 表有 `org_id`，解析为 `org_id[]` 后直接 `AND t.org_id = ANY($org_ids)`，无需 JOIN。`type=2` 同样不参与当前 SQL。

#### 模板 3：轨迹页（`routeinfo/index.vue`、`cartrackinfo/index-car.vue`、`suspicious/historicalTrajectory.vue`：`carNo` + `applyTime1/2`）

```sql
-- 前端字段 -> 绑定变量：
--   carNo        -> $3（routeinfo 传 carNo/plateKey；cartrackinfo 由父组件传 carNo；空值 apiFirst 直接返回空页）
--   applyTime1/2 -> $1 / $2（当前 API 将时间映射到 extime；routeinfo 结束≤开始+31天；cartrackinfo 默认近3个月/≤6个月；historicalTrajectory ≤31天）
-- v3 分区键是 entime：为了既保留当前“通行时间=extime”语义又裁剪月分区，
-- 需要把 entime 下界按最大轨迹跨度回退（$1 - max_span，例如 7 天，需业务确认）；
-- 若业务改为“入口时间”语义，可直接用 $1/$2 作为 entime 范围。
WITH bounds AS (
  SELECT $1::timestamp AS t_start,
         $2::timestamp AS t_end,
         ($1::timestamp - interval '7 days') AS e_start
)
SELECT t.cid, t.entime, t.extime, t.plate, t.en_station_id, t.ex_station_id, t.version_no
FROM jl_data01.zdata_trail_fitting t, bounds b
WHERE t.entime >= b.e_start AND t.entime < b.t_end   -- 驱动 v3 entime 月分区裁剪
  AND t.extime >= b.t_start AND t.extime <= b.t_end  -- 保留当前页面 extime 语义
  AND t.plate LIKE $3 ESCAPE '\'                     -- 完整/前缀/3–6 子串按长度分流
ORDER BY t.extime DESC, t.cid DESC
LIMIT $4 OFFSET $5;
```

说明：当前 ES 路径 `TrafficTable.TRAIL.timeField = extime`，legacy `getHistoryTrail` 与 `TrailPointLoader` 也都只过滤 `extime`；v3 切读后这些查询无法裁剪 `entime` 分区。上模板是 PG 侧修正：`entime` 范围用于分区裁剪，`extime` 范围用于业务语义；若无法确认最大轨迹跨度，则退化为不裁剪并接受扫描全部月分区，或改读路径/改业务时间为 `entime`。

#### 模板 4：直查拟合入口（`/base/fitting/list`，当前前端无页面调用）

```sql
-- 后端 ZdataTrailFittingController.list(ZdataTrailFitting) -> TrafficApiClient.trailFittingPage：
--   envehicleid -> $3；entime -> startTime($1)；extime -> endTime($2)
-- API selectZdataTrailFittingList 实际把 startTime/endTime 都过滤 t.extime；
-- envehicleid 7–10 字符精确，否则 LIKE '%...%'
SELECT t.cid, t.entime, t.extime, t.plate, t.en_station_id, t.ex_station_id, t.version_no
FROM jl_data01.zdata_trail_fitting t
WHERE t.extime >= $1::timestamp
  AND t.extime <= $2::timestamp
  AND (t.plate = $3 OR t.plate LIKE $4 ESCAPE '\')
ORDER BY t.extime DESC
LIMIT $5 OFFSET $6;
```

风险提示：`trailFittingPage` 把 `entime` 放到 `startTime`、`extime` 放到 `endTime`，API mapper 却拿 `startTime` 和 `endTime` 都去比较 `t.extime`（`ZdataTrailFittingMapper.xml` L96-97）；若调用方按字段名传 `entime` 期望按入口时间过滤，实际会按 `extime` 比较。当前前端未调用该入口；启用前需把契约改为显式 `startTime/endTime` 或分别比较 `entime/extime`。另外该 mapper 的短片段 `LIKE` 无最小长度，1 字符会打到 trgm，需在入口补 ≥2/3 字符校验。

#### 模板 5：车牌前缀/全车牌/后 4 位（三个页面通用快速路径）

```sql
-- 以收费流水为例（snapshot 把 transtime 换成 snapshottime，轨迹把 transtime 换成 entime/extime）：
-- 全车牌：前端 vehicleplate/platenumber/carNo 为完整 7–8 位 -> 等值 + 时间
SELECT ... FROM jl_data01.ods_lwzxsfsj_fee_records_01
WHERE transtime >= $1::timestamp AND transtime <= $2::timestamp
  AND plate = $3
ORDER BY transtime DESC LIMIT $4 OFFSET $5;

-- 前缀：赣A -> 走 (plate text_pattern_ops, transtime) B-tree；实测 0.64ms / 42 buffers
SELECT ... FROM jl_data01.ods_lwzxsfsj_fee_records_01
WHERE transtime >= $1::timestamp AND transtime <= $2::timestamp
  AND plate LIKE '赣A%'
ORDER BY transtime DESC LIMIT $4 OFFSET $5;

-- 后 4 位：表达式 B-tree（或加生成列 plate_tail4 并建 (plate_tail4, transtime)）
SELECT ... FROM jl_data01.ods_lwzxsfsj_fee_records_01
WHERE transtime >= $1::timestamp AND transtime <= $2::timestamp
  AND right(plate,4) = $3
ORDER BY transtime DESC LIMIT $4 OFFSET $5;
```

#### 模板 6：收费流水详情/扩展（列表命中 `big_id` 后再回查，不参与模糊）

```sql
-- 列表 SELECT 不取 fee_ext 74 列（API Mapper 的 selectOdsLwzxsfsjFeeRecords01ListVo）；
-- 详情按 big_id 回查扩展字段（对应后端 /base/feerecords/{bigId}）
SELECT ... FROM jl_data01.ods_lwzxsfsj_fee_records_01 t
LEFT JOIN jl_data01.ods_lwzxsfsj_fee_records_01_ext e ON e.big_id = t.big_id
WHERE t.big_id = $1;
```

### 5.6 维护策略

- **分区生命周期**：提前 1–2 个月预建分区（避免 DEFAULT 分区吞数据）；到期按月 `DETACH PARTITION` → 归档/校验 → `DROP TABLE`，不要 `DELETE` 大表。v3 轨迹按月 `entime`，`ensure_trail_v3_partition_month` 已有实现；注意 `pdefault` 必须保持 0 行（70 号验收项）。
- **GIN 维护**：热分区 `autovacuum` 保持开启并调低 `autovacuum_vacuum_insert_threshold`/`autovacuum_analyze_scale_factor`；低峰执行 `VACUUM (ANALYZE)`；查询延迟因 pending list 升高时 `SELECT gin_clean_pending_list('...')`（实测清理后 2.125ms→1.532ms）。不要常规 `fastupdate=off`（WAL 9552 B/行）。
- **REINDEX 触发**：索引体积 > 堆 3× 或 > 基线 2×、或大量更新/删除后；用 `REINDEX INDEX CONCURRENTLY`（PG16 分区父索引实测可用；需预留约 2× 索引空间与 I/O）；逐 leaf 执行避免长事务。
- **统计信息**：批量装载后 `ANALYZE`；新分区无统计信息会导致规划器选错索引。仓库 2 亿表全量 VACUUM 取消，COPY FREEZE 后 ANALYZE 即可。
- **监控**：`pg_stat_user_indexes`（idx_scan/idx_tup_read）、`pg_stat_user_tables`（n_tup_ins/upd、dead）、`pg_relation_size`、`EXPLAIN (ANALYZE, BUFFERS)` 中 `Heap Blocks: exact/lossy`、分区裁剪 `Subplans Removed`、应用侧写入 p99/p99.9 与 pending list flush 尖刺。

### 5.7 写入路径降级开关（写入优先）

| 开关 | 触发条件 | 动作 | 代价/边界 |
|---|---|---|---|
| 批量摄取（首选） | 常态 | 500 行/事务或 COPY 批量写；避免单行自动提交 | 实测 10k 行批量 0.064–0.142s，远低于 3000 单行 2.3s；不消除 GIN pending flush 尖刺 |
| `gin_pending_list_limit` 调大 | 写入 p99 尖刺、pending flush 频繁 | 热分区索引从 64MB 调至 128MB（`ALTER INDEX ... SET`） | 查询扫 pending list 变慢；单次 flush 变大；需配合低峰 `gin_clean_pending_list` |
| 关闭 GIN 批量装载 | 月分区大批导入/回填 | 导入前在目标分区不建 GIN（或先 `DROP INDEX`），用 COPY 装载，再 `CREATE INDEX CONCURRENTLY`（或子分区并发建后 attach） | 导入窗口内该分区模糊查询降级；需业务确认窗口 |
| 热/冷分层 | 数据超过热窗 | 仅热分区保留 GIN；旧月分区只留 BRIN/B-tree；旧数据模糊走异步/离线 | 旧数据查询返回 `degrade=true`/异步任务；符合 ADR-030 |
| 按字段收窄 | 写入压力超预算 | 当前页面本来就只需保留 `plate` 的 GIN（`vehicleplate`/`platenumber`/`carNo`）；若统一查询 API 曾为 `section_name/org_name` 建 GIN，可先停用/删除 | 名称自由文本模糊退化为维表码值/ES；当前三页面的 `plate` 查询仍可用 |
| 禁用 `fastupdate=off` | 不推荐 | 仅在极端“写入延迟必须完全可预测”且能承受 WAL 13× 时评估 | 实测 WAL 9552 B/行，写放大不可接受 |
| 直接停模糊功能 | 故障兜底 | 应用开关把模糊查询路由到精确/码值查询或异步任务，返回降级标识 | 保住写入与精确查询；需前端提示 |

### 5.8 验收清单（与交付目标逐条对应）

1. **扩展/字段判定**：按当前页面实际字段，pg_trgm 只用于 `plate`（`vehicleplate`/`platenumber`/`carNo`）的 3–6 字符子串（热分区）；pg_bigm 仅在 1–2 字任意子串硬需求时替代 pg_trgm；pg_search 只在只读/异步层；zhparser 不在主表。见 §3、§4.6。
2. **DDL 可执行**：§5.3 的 `CREATE INDEX CONCURRENTLY` 可在 PG16/目标库执行；分区父表 `CONCURRENTLY` 限制已规避（逐 leaf + attach）。
3. **查询模板命中索引**：按 §5.5 模板 1–5（分别对应 `feerecords` 的 `vehicleplate/inApplyTime1/2/sectionCodeStr/code`、`snapshotflow` 的 `platenumber/applyTime1/2/sectionCodeStr/code`、轨迹页的 `carNo/applyTime1/2`）执行 `EXPLAIN (ANALYZE, BUFFERS)`，热分区计划出现 `Bitmap Index Scan on ..._plate_trgm` 或 `Index Scan/Index Only Scan on ..._plate_time`，出现分区裁剪，无热分区 `Seq Scan`；1–2 字符查询不得出现 trgm `Bitmap Index Scan` 全量+recheck；legacy PG 路径下部分车牌不再因 `plate =` 精确等值返回 0。
4. **写入优先**：压测 p99/p99.9 写入延迟满足 SLO；pending flush 尖刺可观测；`gin_pending_list_limit=64MB` 生效；批量导入路径可关闭/延后 GIN。
5. **冷热降级**：旧分区无 GIN；模糊查询旧分区走异步/离线并返回降级标识；`fee_ext` 不参与搜索 JOIN。
6. **规模与运维**：月度分区预建/归档/DROP 流程演练；REINDEX CONCURRENTLY 演练；索引数量/体积/写放大记录（项目约束每表 ≤6 索引、写放大 ≤1.8× 需要按实测核对）。
7. **目标库兼容性**：在 openGauss 7 上验证 pg_trgm（及若选 pg_bigm/zhparser/pg_search）的可用性、版本、备份恢复与只读副本；未验证前不把 pg_search 作为主库依赖。

---

## 6. 本地复现与证据索引

```bash
# 本目录 scripts/ 下脚本；PG16.16，库 toll，socket /tmp/pgsock:55433
psql -h /tmp/pgsock -p 55433 -d postgres -f scripts/setup.sql        # 建 500k 样本 + 索引
psql -h /tmp/pgsock -p 55433 -d postgres -f scripts/queries.sql      # trgm 1/2/3 字符、前缀、组合、work_mem
psql -h /tmp/pgsock -p 55433 -d postgres -f scripts/queries2.sql     # 前缀/后4位、组合 GIN、正确性
psql -h /tmp/pgsock -p 55433 -d postgres -f scripts/bigm.sql         # pg_bigm 对照
psql -h /tmp/pgsock -p 55433 -d toll -f scripts/part_test.sql        # 分区 CONCURRENTLY/attach/reloption
python3 scripts/write_bench.py                                      # 写入 WAL/延迟
python3 scripts/spike_bench.py                                      # pending list 尖刺
python3 scripts/extra_test.py                                       # fastupdate=off、work_mem、REINDEX
```

证据文件：

| 文件 | 内容 |
|---|---|
| `evidence/setup.out` | 表/索引体积（heap 52MB；trgm 25MB；combo 30MB；bigm 17.9MB） |
| `evidence/queries.out` | trgm 1/2/3/4 字符计划与耗时、前缀、组合、work_mem |
| `evidence/queries2.out` | 前缀 B-tree vs GIN、后 4 位、组合 GIN、结果正确性 |
| `evidence/bigm.out` | pg_bigm 1/2/3 字符、ILIKE/regex 退化、索引体积 |
| `evidence/write_bench.out` | 单行/批量 WAL 与延迟、索引体积 |
| `evidence/spike_bench.out` | 4MB vs 64MB pending list 尖刺、查询清理前后 |
| `evidence/part_test.out` | 分区父表 CONCURRENTLY 报错、逐分区 attach、reloption、pg_bigm 组合 |
| `evidence/extra_test.out` | fastupdate=off WAL、work_mem lossy、REINDEX 结果 |

仓库证据路径：
- `car-monit-api/docs/flink/evidence/20261228-identity-v3/schema/jl_data01-schema.sql`（四表最新 dump）
- `car-monit-api/car-monit-flink/deploy/sql/opt2/{01-flow-tables,02-trail-tables,03-indexes,05-identity-v3,06-cid-uuid,07-trail-v3,08-cutover-v3}.sql`
- `car-monit-api/car-monit-flink/deploy/sql/06-cold-hot-partitions.sql`
- `car-monit-api/docs/unified-platform/v1.0/{11-架构复核与决策记录,12-v3架构演进与兼容迁移,03-数据库设计}.md`
- `car-monit-api/docs/flink/{56,57,60,71}-*.md`
- `car-monit-api/pro-business-api/.../mapper/xml/{OdsLwzxsfsjFeeRecords01Mapper,ZdataTrailFittingMapper,OdsRtSzdnSnapshotFlowAddcodeMapper}.xml`
- `car-monit-front-new/src/views/base/feerecords/index.vue`（车牌 `vehicleplate`、`inApplyTime1/2`、`sectionCode`/`type`/`code`）
- `car-monit-front-new/src/views/base/snapshotflow/index.vue`（车牌 `platenumber`、`applyTime1/2`、`sectionCode`/`type`/`code`）
- `car-monit-front-new/src/views/manager/routeinfo/index.vue`、`src/views/manager/cartrackinfo/index-car.vue`、`src/views/manager/suspicious/historicalTrajectory.vue`（轨迹页 `carNo`/`plateKey`、`applyTime1/2`）
- `car-monit-backend/ruoyi-admin/src/main/java/com/ruoyi/web/controller/base/{OdsLwzxsfsjFeeRecords01Controller,OdsRtSzdnSnapshotFlowAddcodeController,ZdataTrailFittingController}.java`、`.../controller/manager/CarTrackInfoController.java`
- `car-monit-backend/ruoyi-system/src/main/java/com/ruoyi/integration/api/{TrafficApiClient,TrafficQueryContract}.java`、`.../domain/{OdsLwzxsfsjFeeRecords01,OdsRtSzdnSnapshotFlowAddcode,ZdataTrailFitting,ZdataTrailTracks,CarParaVO}.java`
- `car-monit-api/pro-business-api/.../service/v3/query/{TrafficListFacade,TrafficSearchService,TrailPointLoader}.java`、`.../service/v3/model/TrafficTable.java`、`.../controller/{InternalTrafficQueryController,SysUtilController}.java`
- `car-monit-backend/ruoyi-admin/src/main/resources/application-druid.yml`、`docs/pg-migration/01-MySQL8到PostgreSQL18.7迁移实施与踩坑记录.md`

**未实机项**：pg_search（ParadeDB）未在本机安装/压测，其写入/分区结论依据给定 SuperScan 数据与 ParadeDB 官方文档；zhparser 未安装（依据 README 与语义）；openGauss 7 目标库扩展兼容性未实机（本机为 PG16.16）。这些边界已在正文标注，不把推断当作实测。
