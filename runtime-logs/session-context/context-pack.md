<!--
@description 跨 Agent 上下文包：由 .workbuddy/memory 最近记忆文档自动生成（已脱敏），供 CodeBuddy/WorkBuddy AI 任一 Agent 快速加载
@author Tencent Hunyuan Hy
@date 2026-12-31 22:52:11
-->

# Context Pack（跨 Agent 共享）

> 生成方式：`python3 runtime-logs/session-context/sync_memory.py --apply`；源：`.workbuddy/memory`（Git 管理）。
> 使用：新 Agent 启动时依次阅读本文件、`MEMORY.md`、最近会话交接包与 `git log -5`。

## 记忆索引

- `.workbuddy/memory/MEMORY.md` — 长期事实/索引（人工维护，按需查阅）
- `.workbuddy/memory/2026-12-29.md` — Memory / Handover — 2026-12-29~31 会话（sessionId 90b31f87e6ab456ea6ff5ad2e7a7d2ad）

## 最新记忆摘要（按最近更新排序，节选）

### .workbuddy/memory/2026-12-29.md

# Memory / Handover — 2026-12-29~31 会话（sessionId 90b31f87e6ab456ea6ff5ad2e7a7d2ad）

## 1. backend JDK21 / Spring Boot 4.1.2 升级（提交 98b5a126、858ad42e）

- 目标：backend 与 api 统一 Java 版本并在 WSL 启动验证。
- 版本对齐：JDK 21（`release=21`）；Spring Boot 4.1.2、Spring Framework 7.0.10、Spring Security 7.1.2；共用中间件与 api 一致：Druid 1.2.28、MyBatis-Plus 3.5.18、dynamic-datasource 4.6.0、PageHelper 4.1.1、fastjson2 2.0.66、Hutool 5.8.48、Forest 1.8.0、Elasticsearch 9.5.7（Java API Client）、Kafka 4.4.0、Jackson2 兼容 2.21.7、PostgreSQL 42.7.14、Lettuce 7.5.2。
- 其他迁移：`javax.* -> jakarta.*`、Jackson 3（`tools.jackson.*`）、springfox -> springdoc、jjwt 0.13.0、ShardingSphere 5.5.3（后续清理）、ES 客户端迁移到 9.5.7、Kafka 客户端 4.4.0。
- 验证：`mvn test` 145 项全部通过；jar class major=65，与 api 共用依赖版本一致；WSL `car-monit-backend.service`、`car-monit-api.service` 均 active、OpenJDK 21.0.13；接口冒烟均 code=200（仅 3 个既有非 200：2 个 smoke 预留无 controller 路由、api 缺 `jl_data01.ods_lwzxsfsj_fee_gantry_fusion_01` 致 `/base/feeGantry/list` UPSTREAM_ERROR）。
- 文档：`docs/jdk-migration/06-backend-springboot4-jdk21-migration.md`、`07-backend-wsl-environment.md`、`docs/WSL-共享开发环境说明.md`、`docs/jdk-migration/README.md`。
- 可复用脚本 `runtime-logs/backend-boot4-jdk21/`：`build-backend-jdk21.sh`、`verify-version-alignment.sh`、`restart-backend-systemd.sh`、`verify-runtime.sh`。
- 修复：PG 表 `ods_szdn_toll_station_ip` 缺 `big_id` 列导致列表 500；本地 `sys_dict_type` 主键序列漂移。

## 2. backend 数据链路梳理与数据面清理（提交 4db659f6）

- 文档：`docs/jdk-migration/08-backend-data-link-and-dataplane-cleanup.md`（架构历史、api 链路与代码定位、backend 职责、清理矩阵、体积收益）。
- api 链路：Flink `flink-trail-job` / `flink-trail-cdc` / `flink-trail-search-sync`，Kafka `search-sync`，PG18 `jl_data01`，ES9，`OutboxRelayService` / `SearchSyncConsumer` / `TrafficQueryEngineService`。
- backend 清理：删除 ES 客户端/配置/索引服务；Kafka 配置与 4 个已停用 consumer；CDC 控制器/服务/DLQ（8 个 `/base/cdc/*`）；`SnapshotFlowSyncTask` 全量/增量同步；分区维护、ShardingSphere 配置/算法/查询/同步、一致性校验等死代码；`IdempotentUtil`、`spy.properties`、`sharding-optimization.sql`。
- 清理 Maven 依赖：`spring-kafka`、`elasticsearch-java`、`elasticsearch-rest-client`、`shardingsphere-jdbc/sharding-core`、`mysql-connector-j`(admin)、`p6spy`。
- 保留职责：carmonit 管理域 CRUD（系统/权限/流程/车辆/告警/可疑车/字典/几何等）、Redis 缓存与认证、API 代理读取（`TrafficApiClient`）及本地 legacy 只读兜底；`dws-worker
...[truncated]
