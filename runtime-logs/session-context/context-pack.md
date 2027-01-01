<!--
@description 跨 Agent 上下文包：由 .workbuddy/memory 最近记忆文档自动生成（已脱敏），供 CodeBuddy/WorkBuddy AI 任一 Agent 快速加载
@author Tencent Hunyuan Hy
@date 2027-01-01 21:30:53
-->

# Context Pack（跨 Agent 共享）

> 生成方式：`python3 runtime-logs/session-context/sync_memory.py --apply`；源：`.workbuddy/memory`（Git 管理）。
> 使用：新 Agent 启动时依次阅读本文件、`MEMORY.md`、最近会话交接包与 `git log -5`。

## 记忆索引

- `.workbuddy/memory/MEMORY.md` — 长期事实/索引（人工维护，按需查阅）
- `.workbuddy/memory/2027-01-01.md` — Memory / Handover — 2027-01-01 会话（WSL Docker/Compose 与 kind 全组件）
- `.workbuddy/memory/2026-12-29.md` — Memory / Handover — 2026-12-29~31 会话（sessionId 90b31f87e6ab456ea6ff5ad2e7a7d2ad）

## 全部记忆文档（含历史，按需回源查阅）

- `.workbuddy/memory/2026-11-15.md`（9244 字符）
  - # 2026-11-15
  - ## WSL/k3d 镜像清理、单实例互斥、资源配额、jar 最小化、VHDX 回收（运维交付）
  - ## 下午实机续作：WSL 解禁后的清理、compact、Mandrel 原生镜像
  - ## 晚间收尾：双平台原生镜像构建完成（19:32）
  - ## 21:14–21:26 续作：段错误根因定位 → 应用户要求暂停
  - ## 2026-11-15 深夜 ~ 11-16 凌晨：JDK21 阻塞收敛 + Spring Boot 4 native 版本门槛
- `.workbuddy/memory/2026-11-16.md`（3673 字符）
  - ## 2026-11-16 下午：Boot3 native 打到"构建成功"，进度文档落盘
  - ## 2026-11-16 下午收官：JDK25 native 打通 + 全矩阵 JVM 验证
  - ## 晚间：WSL/ext4 全量构建 + 业务对拍
- `.workbuddy/memory/2026-11-17.md`（8900 字符）
  - # 2026-11-17 工作日志（公开仓库安全加固 + CICD 实测收尾）
  - ## 承接 11-16
  - ## 全分支 workflow 加固（12 分支 / 61 处）
  - ## 云 runner 账单阻塞与解决
  - ## 云 runner 暴露的 6 类既存 CI 缺陷（全修复）
  - ## native artifact 体积 bug（关键）
- `.workbuddy/memory/2026-11-18.md`（3256 字符）
  - # 2026-11-18 工作日志
  - ## 拉取远程与分支同步
  - ## GitHub API 凭据免弹窗
  - ## Invalid workflow 全量修复
  - ## H8 backend native（仍未通过）
  - ## H9 跨语言对比（run `44219301360`）
- `.workbuddy/memory/2026-11-19.md`（3133 字符）
  - # 2026-11-19 工作日志
  - ## 流程调整
  - ## DB 升级 GA 收尾
  - ## H9 跨语言 Rust 完成
  - ## H8 backend native 迭代（收尾时仍在进行）
  - ## 关键远端提交
- `.workbuddy/memory/2026-11-20.md`（1842 字符）
  - # 2026-11-20 工作日志
  - ## Java POM 升级与云 runner 验证
  - ### 目标与流程
  - ### 认证
  - ### POM/代码修复链
  - ### 云端验证结果
- `.workbuddy/memory/2026-11-21.md`（2346 字符）
  - # 2026-11-21 工作日志
  - ## Java native 与跨语言云 runner 重跑
  - ### 结果
  - ### 关键修复链
  - ## 历史脚本注释
  - ## 凭据免弹窗
- `.workbuddy/memory/2026-11-22.md`（3591 字符）
  - # 2026-11-22 工作记忆
  - ## Java 全版本 JUnit 全接口与压测
  - ### 完成内容
  - ### 关键修复链
  - ## Java25 Boot4 跨语言全接口对齐与压测
  - ### 完成内容
- `.workbuddy/memory/2026-11-23.md`（2855 字符）
  - # Memory / Handover
  - # WSL 本地实测检查点（2026-11-23）
  - ## 1. 工作区文件检查
  - ## 2. 纠错过程
  - ## 3. 当前结果
  - ## 4. 复现步骤
- `.workbuddy/memory/2026-11-24-WSL容器别名变更.md`（424 字符）
  - # WSL 容器别名变更（2026-11-24）
  - ## 用户确认的新别名
  - ## Elasticsearch 资源调整
  - ## 对当前任务的影响
- `.workbuddy/memory/2026-11-24-基准口径纠错.md`（392 字符）
  - # 2026-11-24 基准口径纠错
  - ## 用户纠正
  - ## 新口径
  - ## 保留项
- `.workbuddy/memory/2026-11-24.md`（4776 字符）
  - # Memory / Handover
  - ## 2026-11-24 全语言非 200 清零闭环
  - ### 结果
  - ### 纠错过程
  - ### 复现步骤
  - ### 脚本索引
- `.workbuddy/memory/2026-11-25.md`（9754 字符）
  - # Memory / Handover — 2026-11-25 只读端点结构对齐云端化
  - ## 背景与目标
  - ## 已完成
  - ### 1. 新建 `readonly-parity-cloud.yml`（两仓库 master 均已推送）
  - ### 2. CI 迭代（后台 run 实证）
  - ### 3. 差异根因（重要，避免误判为代码 bug）
- `.workbuddy/memory/2026-11-28.md`（3665 字符）
  - # Memory / Handover — 2026-11-28 Python 3.15.2 全栈升级与验证
  - ## 背景与目标
  - ## 本地环境
  - ## 依赖兼容性问题与处置（据实记录）
  - ## 验证结果（本地）
  - ## 云端配置更新
- `.workbuddy/memory/2026-11-30.md`（6796 字符）
  - # Memory / Handover — 2026-11-30 Windows 26H2 + WSL 镜像网络环境恢复
  - ## 背景
  - ## GitHub 连接修复
  - ## WSL 反复重启根因（重要）
  - ## 服务编译与启动
  - ## Windows 侧端口访问（镜像网络限制）
- `.workbuddy/memory/2026-12-29.md`（10127 字符）
  - # Memory / Handover — 2026-12-29~31 会话（sessionId 90b31f87e6ab456ea6ff5ad2e7a7d2ad）
  - ## 1. backend JDK21 / Spring Boot 4.1.2 升级（提交 98b5a126、858ad42e）
  - ## 2. backend 数据链路梳理与数据面清理（提交 4db659f6）
  - ## 3. 单一仓库 + WSL 运行布局 + runtime-logs 统一（提交 backend 3c6021ed、dc7f709d；api 24bd4d80、666301e3）
  - ## 4. build staging 精简 + Flink / Iceberg(Lakehouse) 同构构建部署（提交 backend d1d1c6c3、api b60ae0b6）
  - ## 5. legacy 种子数据对比（最早基准 D:\carmonitdb.sql + D:\jl_data01.sql）
- `.workbuddy/memory/2027-01-01.md`（8129 字符）
  - # Memory / Handover — 2027-01-01 会话（WSL Docker/Compose 与 kind 全组件）
  - ## 1. 环境与最终运行态
  - ## 2. 本轮完成的实机验收（全部通过）
  - ## 3. 资产索引
  - ## 4. 镜像治理已落地（2027-01-01 后续，脚本 201-212）
  - ## 5. 下一步（详见任务状态文档）

## 最新记忆摘要（按最近更新排序，节选）

### .workbuddy/memory/2027-01-01.md

# Memory / Handover — 2027-01-01 会话（WSL Docker/Compose 与 kind 全组件）

## 1. 环境与最终运行态

- WSL 发行版 `openEuler-24.03-LTS-SP4`（12GB 内存 / 6 CPU），Windows 仓库 `D:\work\IdeaProjects\car-monit-backend-new`（master），`runtime-logs` 在仓库内（`D:\work\runtime-logs` 为 junction）。
- kind 集群 `cilium-lab`（context `kind-cilium-lab`）：1 control-plane（带 `NoSchedule` 污点）+ worker + worker2，Cilium CNI。
- `car-monit` 命名空间最终状态（全部健康）：
  - Kafka 4.4.0 HA：StatefulSet `kafka-ha` 3 节点 KRaft（combined broker+controller，PVC 3Gi/节点，RF3/minISR2/unclean=false），quorum 3 voters；单机 `car-monit-kafka` 可经 `144-kafka-mode.sh` 切换。
  - ES 9.5.7 HA：StatefulSet `es-ha` 3 节点 master+data（PVC 4Gi/节点，heap 384m，security/ML 关闭），green 3 节点。
  - Flink 2.2.1 HA：JM×2（主备，ConfigMap `car-monit-flink-cluster-config-map` 选主）+ TM×1（4 slots），共享 PVC 5Gi；薄作业 jar 提交 `TrailPipelineJob`，JobID `bfc9ac7b3695bf52b0476d078376169f` RUNNING（7 running + 1 bootstrap finished，total 8）；强杀 JM 接管并 checkpoint 恢复、强杀 TM 自动恢复均验收通过。
  - CNPG PG HA 2 实例（`car-monit-pg-ha-1/2`，服务 `car-monit-pg-ha-rw:5432`）；Redis Cluster 6 节点 + TLS。
  - 业务 Pod：`car-monit-api`、`car-monit-backend`、`car-monit-front`、`car-monit-flink-search-sync` 1/1；`car-monit-flink-cdc` HA 2/2 + PDB（`k8s/41a-flink-cdc-ha.yaml`）。
- `lakehouse` 命名空间（最终 HA 运行）：
  - `lakehouse-iceberg-rest`×2、`lakehouse-ingest`×2、`lakehouse-api`×2 全 2/2 + 3 个 PDB；Service `iceberg-rest:8181`、`lakehouse-api:8080`；全部 Pod 固定 `nodeSelector: kubernetes.io/hostname=cilium-lab-worker`，共享 RWO PVC `lakehouse-warehouse`（5Gi，local-path）。
  - 镜像 `car-monit-lakehouse:kind`（在 1.0.0 基础上烘焙 registry/contracts/examples 到 `/etc/lakehouse`，由 194 构建并 kind load）与 `tabulario/iceberg-rest:1.6.0`。
  - CNPG 中已创建库 `iceberg`/角色 `iceberg`；Iceberg REST Catalog JDBC 指向 `car-monit-pg-ha-rw.car-monit.svc.cluster.local:5432/iceberg`；warehouse 用本地文件路径 `file:///warehouse/`（HadoopFileIO）。
  - 测试期间写入 Kafka topic `traffic.raw.v1`（RF3/6 分区）与表 `bronze.bronze_raw_event` 共 36 条样本；API `/v1/status`、`/healthz`、`/readyz`、`/metrics` 已验。
- WSL Docker：
  - `/srv/compose/wsl-services/docker-compose.yml`：单机 og7、kafka4.4（9092）、es9（9200）、pg18=cmt-pg18（5433，PG 18.7 + Citus 14.2）、mosquitto、redis-single（6379）；`legacy` profile（mysql8/opengauss3）保留。容器名已对齐（kafka4.4/es9），历史手工 `

...[truncated]

被截断部分包含的章节（完整内容见源文档）：
- ## 2. 本轮完成的实机验收（全部通过）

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

...[truncated]

被截断部分包含的章节（完整内容见源文档）：
- ## 3. 单一仓库 + WSL 运行布局 + runtime-logs 统一（提交 backend 3c6021ed、dc7f709d；api 24bd4d80、666301e3）
