<!--
@description 统一数据架构下 car-monit-api 与 car-monit-backend 的数据链路梳理、架构历史、
             数据写职责判定，以及 backend 清除 ES/Kafka/CDC/全量增量同步/ShardingSphere 等
             数据面代码与 Maven 依赖的清理记录、代码定位与体积收益。
@author Tencent Hunyuan Hy
@date 2026-12-29 11:45:00
-->

# backend 数据链路梳理与数据面清理说明

> 结论先行：backend 的定位是**管理端 / BFF / 权限与业务编排**，只拥有 `carmonit` 管理域与少量
> T-11 指定的独立 DWS worker；车辆流水、轨迹、检索、导出与 ES 同步由 api + Flink 数据链路负责。
> 本次已将 backend 内的 **ES、Kafka、CDC、全量/增量同步、分区/分表维护、ShardingSphere、
> 以及相关死代码与 Maven 依赖全部清除**，`ruoyi-admin.jar` 从 **161.72 MB / 316 jars**
> 降至 **110.93 MB / 211 jars**（减少 **50.79 MB，-31.4%**）。

## 1. 基线与范围

| 项 | 值 |
| --- | --- |
| 拉取时间 | 2026-12-29 11:00（WSL） |
| api 基线 | 分支 `docs/unified-lakehouse-v1`，提交 `7e8394aa`（含 12-29 最新任务交接） |
| backend 基线 | 分支 `master`，迁移文档提交 `858ad42e` 之上的本次清理 |
| 运行环境 | WSL2 openEuler 24.03，JDK21，PG18（`cmt-pg18`），Redis 8.2，ES 9.5.7，Kafka 4.4.0 |
| 验证 | `mvn test` 145 项通过；smoke 87 个接口中 84 个 `code=200`（3 个为既有非清理回归）；systemd 后端/API 均 active |

## 2. 架构历史（来自 api 分支文档）

| 时间 | 阶段 | 关键变化 | 文档定位 |
| --- | --- | --- | --- |
| 2025-08 | P0~P2 | 多语言工程并存，先完成仪表盘/安全/栈升级；明确 API 是统一数据门面 | `car-monit-api/docs/overview/architecture.md` |
| 2026-08 | P3~P6 | 双数据源/星型模型/导出任务/性能基线；Flink + PG + Redis 试验 | 同仓库 `docs/overview/架构演进与代码现状2026-08-20.md` |
| 2026-09-13 | P7 终结 | 统一架构验证完成，遗留双实现架构方向性失败 | `car-monit-api/docs/overview/项目梳理-分层功能-代码位置-0818.md` |
| 2026-10-27~11-04 | v1.4.0 统一架构 | 三仓统一真实设计、资源收缩、轮次评审归档；目标由「新写一份」转为让现有两仓承担独立职责 | `docs/unified-platform/版本归档.md` |
| 2026-11-15 | 新 schema / V3 双写 | opt2 新 schema、V3 接口契约、v3 数据写入适配 | `docs/flink/53-大屏极速检索新schema方案-20261113.md`、`docs/flink/57~60` |
| 2026-11-25 | T-11 去写化 | `dws-worker` 独立进程承接 `dws_*` 单写者，Backend 禁止直连事实库/ES/Kafka | `docs/unified-platform/18-T11去写化冻结清单.md`、`write-domains.md` |
| 2026-12-16 | ES9 迁移 | 集群与 api 客户端升到 ES 9.5.7，记录 PG18/ES9/Kafka 4.4 联调与硬件约束 | `docs/2026-12-16-ES9迁移与WSL环境交接.md` |
| 2026-12-20 | 架构审计 | 指出 dws-worker 未停掉旧写者、ES9 客户端、OPT2 大包等风险 | `docs/reviews/2026-12-20-unified-lakehouse-v1-审查报告.md` |
| 2026-12-28~29 | opt2 全链路 + outbox v2 | 100 万三表造数 → Flink CDC → ES 回填/回查 e2e；Outbox 契约 v2 双消费 DLQ=0、搜索 28ms | `docs/flink/68~71-*.md`、`docs/flink/70-新schema全链路e2e实测-20261229.md` |

核心架构原则（`docs/unified-platform/README.md`、`write-domains.md`）：

- 唯一写者矩阵：`jl_data01` 事实库由 Flink 任务写入，API 只读/业务侧 Outbox 写；`dws_*` 归 Backend 业务域；
  `search_sync_outbox` 是写 ES 的唯一入口，API/Flink 双消费最终写入 ES。
- 禁止 Portal/Backend 直连 ES、Kafka、Iceberg、Trino、StarRocks、OBS；Backend 目标是不直连事实库，
  通过 API 内部接口取数（现有 legacy `carmonit` 副本仅作兼容读兜底）。

## 3. api 数据链路（当前最新）

代码根：`/mnt/d/work/IdeaProjects/car-monit-api`

```
采集/模拟(IoTDA/Simulator/Flume)
  └─▶ Kafka traffic.raw.v1
        └─▶ Flink flink-trail-job (TrailPipelineJob)
              ├─▶ PG18 jl_data01: ods_* / zdata_trail_fitting_v3 / opt2 表 (RawOdsJdbcSink/TrailFittingJdbcSink)
              ├─▶ Redis 实时轨迹 (RedisLiveTrailSink)
              └─▶ Kafka DLQ (KafkaDlqSink)
PG18 WAL
  └─▶ flink-trail-cdc (Debezium CdcCaptureMain) ─▶ Kafka CDC/outbox 事件
        ├─▶ flink-trail-search-sync (SearchSyncJob → EsBulkSink) ─▶ ES 9.5.7
        └─▶ api OutboxRelayService / SearchSyncConsumer（可选双消费，group=search-sync-api）
```

读链路（api 进程，9902）：

- Controller：`pro-business-api/src/main/java/com/ruoyi/base/controller/`（如
  `OdsRtSzdnSnapshotFlowAddcodeController.java`、`OdsLwzxsfsjFeeRecords01Controller.java`、
  `ZdataTrailFittingController.java`、`controller/v3/TrafficV3Controller.java`、
  `controller/v3/TrafficAdminV3Controller.java`）。
- 查询引擎切换：`pro-business-api/src/main/java/com/ruoyi/base/service/v3/query/TrafficQueryEngineService.java`；
  配置 `traffic.query.engine=legacy|es`（`application.yml`，WSL 默认 `legacy`）。
- 检索/同步实现：
  - `service/v3/es/TrafficDocumentBuilder.java`（文档构造）
  - `service/v3/sync/OutboxRelayService.java`（轮询 `jl_data01.search_sync_outbox` → Kafka topic `search-sync`）
  - `service/v3/sync/SearchSyncConsumer.java`（`@KafkaListener` 消费 `search-sync`，group `search-sync-api`）
  - `service/v3/sync/EsBulkIndexer.java`（ES 9.5.7 bulk 写入；`traffic.sync.enabled` 默认 `false`）
  - `service/v3/config/TrafficV3Properties.java`（topic/group/开关配置）
- 离线回填/管理工具：`car-monit-flink/flink-trail-tools` 的 `EsBackfillCli` / `EsAdminCli` /
  `DeriveFieldCli`，以及 `TrafficAdminV3Controller` 的后台管理端点。
- 当前 WSL 默认：`TRAFFIC_QUERY_ENGINE=legacy`、`TRAFFIC_SYNC_ENABLED=false`（从 `application.yml`
  与 `/srv/env/wsl-prod.env` 读取）；ES/Kafka 通道具备但默认不启用，Flink/ES 链路由 api 仓维护的
  Flink 模块与部署脚本承担。

## 4. backend 数据链路（清理前 As-Is）

代码根：`/mnt/d/work/IdeaProjects/car-monit-backend-new`

1. **外部读取（保留）**
   - `ruoyi-system/src/main/java/com/ruoyi/integration/api/`：`TrafficApiHttpClient`（RestClient +
     `ResilientApiExecutor` 熔断/重试/超时/内部令牌头）、`TrafficApiClient`、`TrafficApiInternalEndpoint`、
     `TrafficApiProperties`。
   - `ruoyi-system/src/main/java/com/ruoyi/base/service/forest/` 与各 `controller/base`：通过 Forest
     调 api 或读本地 `carmonit` legacy 表兜底（`OdsRtSzdnSnapshotFlowAddcodeMapper`、
     `OdsLwzxsfsjFeeRecords01Mapper`、`ZdataTrailFittingMapper` 等）。
2. **本地管理写（保留）**
   - `ruoyi-admin/.../controller/{system,flow,manager,base}` + `ruoyi-system/...` Mapper，读写
     PG18 `carmonit` schema 的业务/管理表（`sys_*`、`flow_*`、`car_*`、`base_*`、`geometry`、
     `biz_*` 等）；Redis 负责登录/验证码/缓存/大屏指标与 suspicious 同步。
3. **遗留第二数据面（本次清除）**
   - ES：`ruoyi-framework/.../config/ElasticsearchConfig.java`、
     `ruoyi-system/.../base/elasticsearch/service/SnapshotFlowElasticsearchService.java`、
     `.../document/SnapshotFlowDocument.java`；只在 cdc/kafka 消费链中使用，无 HTTP 入口。
   - Kafka：`KafkaConfig.java` + `ruoyi-system/.../base/kafka/consumer/` 4 个 consumer；
     所有 `@KafkaListener` 行均已被注释，实际无消费。
   - CDC：`ruoyi-admin/.../controller/base/CdcController.java` + `base/service/cdc/*`（8 个手动
     HTTP 端点 `/base/cdc/*` 与 `DeadLetterQueueService/CdcRetryTask`，无前端调用，消费者已停）。
   - 全量/增量同步：`ruoyi-quartz/.../task/SnapshotFlowSyncTask.java`（GaussDB HTTP → MySQL
     月分表真实全量/增量同步，依赖 Forest + ShardingTableUtil + SnapshotFlowMapper，无调度入口，
     工程 `sys_job` 为空且无 `@EnableScheduling`）。
   - 分区/分表：`PartitionMaintenanceTask`、`ShardingSphereConfig`、`base/sharding/*`、
     `base/task/ShardingTableTask`、`base/service/sharding/*`、`Serial...SnapshotFlowMapper`/
     `ShardingSnapshotFlowMapper`、`DataConsistencyService`、`CrossMonthQueryService`、
     `ViewMaintenance*`、`Partition*QueryService`、`PartitionMappingCache`、`IdempotentUtil` 等
     均无活动调用方（`sharding.enabled` 未配置，ShardingSphere 数据源未启用）。

## 5. 清理判定矩阵

| 能力 | 判定 | 依据 | 处置 |
| --- | --- | --- | --- |
| Elasticsearch 客户端/配置/索引服务 | **清除** | 仅被已停的 Kafka/cdc 链引用；api 负责 ES 9.5.7 与 outbox/CDC 同步 | 删除 3 个类 + 全 POM 依赖/配置 |
| Kafka 生产者/消费者/配置 | **清除** | 4 个 consumer 的 `@KafkaListener` 全部注释，无活动监听器；api/Flink 负责 Kafka | 删除配置类/4 个 consumer + spring-kafka 依赖 + application.yml 配置 |
| CDC（CdcController/Service/Retry/DLQ） | **清除** | 级联依赖 Kafka+ES；前端无调用；无活动消费者 | 删除 6 个类 + `cdc` 相关配置 |
| 全量/增量同步（SnapshotFlowSyncTask） | **清除** | 目标为旧 GaussDB→MySQL 月分表；无 `@Scheduled` 生效入口、无 sys_job | 删除任务/分表工具/Mapper |
| 分区维护/校验/一致性/视图优化 | **清除** | 无调用方，均为旧数据面维护/优化代码 | 删除对应 task/service/impl/cache |
| ShardingSphere | **清除** | `sharding.enabled` 未开启，仅被同步任务/分片算法使用 | 删除配置/算法/Mapper + 依赖 |
| IdempotentUtil | **清除** | 唯一引用 `idempotent.redis.prefix` 已在清理 Kafka 后无使用者 | 删除工具类与配置 |
| `carmonit` 管理域 CRUD（system/flow/manager/base） | **保留** | 管理端唯一写入口；前端依赖（用户/角色/流程/警告/可疑车/字典/几何等） | 保留 Mapper/Service/Controller，仅清理死代码 |
| 本地 legacy 读兜底（ODS/DWD/Zdata 读接口） | **保留** | 前端仍调用 `/base/*` 列表/导出；API 不可用时降级读取 | 保留只读查询链路与 Forest/TrafficApiClient |
| `dws-worker` 独立模块 | **保留（独立部署）** | T-11 明确 `dws_*` 归 Backend 业务域单写者；写 `jl_data01.dws_*`、`dim_plate_color`、`search_sync_outbox`，不在 `ruoyi-admin.jar` 内 | 保留源码/模块，WSL 当前未部署；未来 Gold/StarRocks 接管后另行下线 |

> **Backend 数据职责最终口径**：管理域事务写（`carmonit` schema）+ 权限/流程/业务编排 +
> API 读取代理/本地 legacy 只读兜底 + Redis 缓存；`dws-worker` 作为独立模块只承担 T-11 指定的
> DWS 预聚合/出箱数据生产。**不写车辆事实库 `jl_data01`（除 dws-worker 白名单表）、不直连 ES/Kafka/CDC。**

## 6. 代码与配置删除清单

- 删除 Java 类（42 个文件，含此前 `backend-deep` 死代码）：
  - ES/Kafka/CDC：`ElasticsearchConfig`、`KafkaConfig`、`SnapshotFlowElasticsearchService`、
    `SnapshotFlowDocument`、4 个 `base/kafka/consumer/*`、`CdcController`、`base/service/cdc/*`（5 个）。
  - 同步/分区/分片：`SnapshotFlowSyncTask`、`PartitionMaintenanceTask`、`base/sharding/*`（4）、
    `base/service/sharding/*`（4）、`base/task/ShardingTableTask`、`ViewMaintenanceTask`、
    `ShardingSphereConfig`、`DataConsistencyService`、`CrossMonthQueryService`、
    `ViewMaintenanceOptimizationService`、`ViewMaintenancePerformanceService`、
    `IPartitionQueryService`、`PartitionQueryServiceImpl`、`PartitionMappingCache`、
    `PartitionParallelQueryService`、`SnapshotFlowMapper` + XML、`ShardingSnapshotFlowMapper` + XML、
    `IdempotentUtil`。
- 删除资源：`ruoyi-admin/src/main/resources/spy.properties`、`sharding-optimization.sql`。
- `application.yml` 删除 `kafka:*`、`elasticsearch:*`、`idempotent.redis:*`、`snapshot.flow.sharding:*`、
  `sharding:*` 配置段；保留 `spring.data.redis`、`pagehelper`、`traffic-api`、`vehicle-monitor` 等。
- `pom.xml` 删除：`elasticsearch-java`、`elasticsearch-rest-client`、`spring-kafka`、`kafka-clients`、
  `shardingsphere-jdbc`、`shardingsphere-sharding-core`、`mysql-connector-j`（admin，dws-worker 保留）、
  `p6spy`；同步删除根 POM 对应 properties 与 dependencyManagement。
- 保留的中间件依赖：PostgreSQL JDBC 42.7.14、Druid 1.2.28、MyBatis-Plus 3.5.18、dynamic-datasource 4.6.0、
  PageHelper 4.1.1、Lettuce 7.5.2、Spring Boot 4.1.2、Jackson3 + Jackson2（jjwt-jackson 兼容）、
  Forest 1.8.0、Hutool 5.8.48、POI/EasyPOI（导出）、OSHI/JNA（监控）。

## 7. 验证与体积收益

| 指标 | 清理前 | 清理后 | 变化 |
| --- | --- | --- | --- |
| `ruoyi-admin.jar` 压缩体积 | 161.72 MB | **110.93 MB** | **-50.79 MB (-31.4%)** |
| jar 内依赖 jar 数 | 316 | **211** | -105 |
| ES/Kafka/ShardingSphere/MySQL/p6spy 依赖 | 存在 | **全部为 0** | 见 `verify-version-alignment.sh` 门禁 |
| 单元测试 | 145 通过 | **145 通过** | `mvn -B test` |
| 后端接口冒烟 | 87 接口 84×200 | **87 接口 84×200** | 3 个既有问题不变（2 个无 controller 路由 + api 侧缺表） |
| 运行时 | systemd active / JDK21 | **active / JDK21** | `verify-runtime.sh` PASS |

新增/更新验证门禁：`runtime-logs/backend-boot4-jdk21/verify-version-alignment.sh` 现会断言：
- backend POM 与 api 保留的共用版本一致；
- `ruoyi-admin.jar` 中不得出现 `elasticsearch-*`、`kafka-clients-*`、`spring-kafka-*`、`zstd-jni-*`、
  `snappy-java-*`、`lz4-java-*`、`shardingsphere-*`、`mysql-connector-*`、`p6spy-*`、`avatica-core-*`、
  `jts-core-*`；
- backend 源码与 `pom.xml` 不得再引入上述客户端。

## 8. 后续建议

1. 继续把 backend 中 ODS/DWD 维度字典的写入口迁到 api 的 `dim_*`/管理接口，最终使
   `carmonit` 的 legacy `ods_*/zdata_*` 表退化为只读或下线。
2. `dws-worker` 当前未接入 WSL systemd；上线前需确认源 MySQL `carmonitdb` 与目标 PG18
   `jl_data01.dws_*` 表已就绪，或按架构演进迁到 StarRocks/Gold 后移除。
3. API 若启用 `traffic.sync.enabled=true`/`traffic.query.engine=es`，需同步启动 Kafka 消费者与
   Flink CDC/search-sync 作业；这不是 backend 的职责。
4. 历史跨语言对拍 workflow 仍依赖旧 MySQL/JDBC，建议归档或统一迁到当前 PG18/JDK21 主链路。
