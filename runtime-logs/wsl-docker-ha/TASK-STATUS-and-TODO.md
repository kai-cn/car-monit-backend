<!--
@description 任务现状与遗留项清单：WSL Docker Compose / kind 集群全组件单机与高可用部署、metrics-server、RustFS S3 对象存储与 S3 客户端抽象、遗留项收口。
@author Tencent Hunyuan Hy
@date 2027-01-01 23:35:00
@usage 每轮会话结束更新本文件；新会话从“遗留项”按优先级接续。
@dependencies 关联文档：runtime-logs/wsl-docker-ha/REPORT.md、runtime-logs/HANDOVER-wsl-kind-docker-compose.md、runtime-logs/wsl-image-mgmt/IMAGE-MANAGEMENT.md
-->

# 任务现状与遗留项（WSL Docker/Compose 与 kind 全组件）

## 1. 任务现状（已完成并验收）

| # | 任务 | 状态 | 部署配置 | 验收证据 / 结果 |
|---|---|---|---|---|
| 1 | kind 生产形态基础组件（Kafka/ES/Flink HA + Redis TLS + PG HA） | 完成 | `wsl-kind-cilium/k8s/{22a-kafka-ha,23a-es-ha,40a-flink-ha}.yaml` 等 | Kafka 3 KRaft（quorum 3）；ES 3 节点 green；Flink 2JM+1TM K8s HA 作业 `bfc9ac7b...` RUNNING（7 running + 1 bootstrap finished）；Redis 6 节点 TLS；CNPG 2/2 |
| 2 | 原 WSL Docker Compose 单机 + Kafka/ES/Flink HA Compose | 完成 | `/srv/compose/wsl-services/docker-compose.yml`；`/srv/compose/wsl-ha/{kafka-ha,es-ha,flink-single,flink-ha}-compose.yml` | 173-178：单机 Kafka/ES/Flink 通过；Kafka HA 杀 leader 后 ISR2 可读写并回 3；ES HA 杀节点可读写并恢复；Flink HA 3s 接管并从 checkpoint 恢复 |
| 3 | Redis 单机/HA + PG 单机/HA（Compose） | 完成 | `redis-ha-compose.yml` + `redis-ha/redis.conf.tpl`；`pg-ha-compose.yml` + `pg-ha/{Dockerfile,patroni.yml.tpl}` | 182/183：Redis 单机 PING/读写；6 节点 Cluster 杀主 8s 晋升、重启 6 节点 ok；184/185：PG 单机 18.7+Citus 14.2；Patroni+etcd 杀主 21s 切主无丢数据、旧点回归 replica |
| 4 | Flink CDC（OutboxRelay）Compose 单机/HA + kind 单机/HA | 完成 | `cdc-single-compose.yml` / `cdc-ha-compose.yml`；`k8s/41-flink-cdc.yaml` / `k8s/41a-flink-cdc-ha.yaml` | 189：单机 5 条 SENT(+5 偏移)；HA 杀 cdc1 后 cdc2 续传（总 +15）；190：kind 单机 +5；HA 2/2+PDB，强杀 Pod 剩余续传，总 +15，最终保持 HA |
| 5 | Lakehouse Compose 单机/HA + kind 单机/HA（RustFS S3） | 完成 | `k8s/50-lakehouse-common.yaml`（含 RustFS）+ `50-lakehouse-single.yaml` / `50-lakehouse-ha.yaml`；`compose/lakehouse-{single,ha}-compose.yml`（含 rustfs）；镜像构建 181g/194 | 186：RustFS `lakehouse`/`car-monit-media` 桶创建、12 条→12 行/43 warehouse 文件；187：HA 杀 api1/ingest1 仍处理，24 行，`committedOffsets=24`、58→113 文件；192：kind 单机 12 行→HA 2/2×3+3 PDB，杀 ingest/api Pod 后 `LAKEHOUSE_KIND_OK`，最终 offsets=36、41 行（5 行为强杀重放重复）、RustFS 113 文件、NodePort 30081 |
| 6 | 镜像副本盘点与单副本方案 | 完成分析（未执行进一步清理） | `wsl-image-mgmt/195~199` + `IMAGE-MANAGEMENT.md` | 宿主 Docker 17.85GB→7.78GB；节点 containerd 15/17/19GB→1.5/11/4.7GB；本地 registry 唯一镜像源；本轮新增镜像：`car-monit/metrics-server:0.7.2`、`rustfs/rustfs:latest`（已加载 worker/worker2）、重建 `car-monit-lakehouse:1.0.0/kind` |
| 7 | 记忆/交接文档 | 完成 | `.workbuddy/memory/2027-01-01.md`、`.workbuddy/memory/MEMORY.md`、`runtime-logs/HANDOVER-wsl-kind-docker-compose.md`、本文件 | 已推送（本轮更新随本次提交推送） |
| 8 | kind metrics-server（`kubectl top`） | 完成 | `k8s/00-metrics-server.yaml` + 脚本 `213-install-metrics-server.sh` | 外网 registry.k8s.io / Docker Hub CDN 不可达，改为 Go 源码编译 metrics-server v0.7.2 静态二进制装入 alpine:3.20 生成 `car-monit/metrics-server:0.7.2`；APIService `v1beta1.metrics.k8s.io` Available=True；`kubectl top nodes` 与 `kubectl -n car-monit top pods` 正常输出 |
| 9 | RustFS S3 对象存储 + S3 客户端抽象 | 完成 | `k8s/50-lakehouse-common.yaml`（rustfs Deployment/Service/PVC/Secret）；`compose/*.yml` rustfs 服务；`214-prepare-rustfs-image.sh`；`car-monit-api` 提交（`src/lakehouse/storage/`、config/catalog/media/cli/offsets/writer） | 镜像 `rustfs/rustfs:latest`（GHCR 镜像站拉取，811MB）；`LAKEHOUSE_WAREHOUSE=s3://lakehouse/warehouse`；`lakehouse s3-init`/bootstrap 幂等建桶；S3Client 协议 + S3Settings + 工厂注册表（boto3 默认 / minio 可选可切换）+ 媒体存储注入；RustFS 上 12 项 S3 媒体语义测试 10 通过；测试 724 passed/10 skipped（venv，含 RustFS S3 媒体测试） |
| 10 | 遗留项收口（T3/T4/T10/T13 等） | 完成 | `50-lakehouse-*` 去除 nodeSelector/RWO 依赖；NodePort 30081；`offsets.py`/`writer.py` 位点合并；`wsl-image-mgmt/211-post-reboot-health.sh` 自动修复 Redis Cluster；`193` 修复 Flink leader Pod 匹配 | T3：lakehouse 不再绑定 worker 节点与仓库 PVC，可跨节点调度；T4：`NodePort 30081` 在 worker/worker2 节点 IP 上 `/healthz` 200，`/v1/status`/`/v1/schema`/`/v1/offsets`/`/v1/maintenance/plan` 200，`/api/v1/lake/captures` 与 `/media/*` 正确返回 503（未物化/未配置目录）而非 404；T10：多副本位点按分区合并最近快照，187 `committedOffsets=24=表 24 行`、192 offsets=36；T13：本轮 WSL 重启后执行 136 修复 recovered，211 已内置自动检测+修复 |

## 2. 当前运行态快照（2027-01-01 23:30）

- kind（context `kind-cilium-lab`）：
  - `car-monit`：Kafka HA 3/3、ES HA 3/3 green、Flink HA JM2+TM1（作业 RUNNING 7 running + 1 finished）、CNPG 2/2、Redis Cluster 6/6、api/backend/front/search-sync 1/1、CDC HA 2/2+PDB；metrics-server 1/1（kube-system），APIService Available=True。
  - `lakehouse`：rustfs 1/1（PVC `rustfs-data` 5Gi Bound，桶 `lakehouse`/`car-monit-media`，113 个 warehouse 对象）、iceberg-rest 2/2、ingest 2/2、api 2/2，3 个 PDB；warehouse=`s3://lakehouse/warehouse/bronze/bronze_raw_event`；`/v1/status` offsets=36、snapshots=5、latestRows=5、表 41 行（36 去重事件+5 强杀重放重复）；`lakehouse-api` Service 为 NodePort 30081。
  - 镜像：`car-monit-lakehouse:kind`（最终含 storage 抽象、boto3、位点合并修复，已 load 3 节点）；`rustfs/rustfs:latest`（load 到 worker/worker2）；`car-monit/metrics-server:0.7.2`（load 3 节点）；`tabulario/iceberg-rest:1.6.0`。
- WSL Docker：单机 `kafka4.4/es9/cmt-pg18/og7/redis-single/mosquitto` 均为停止基线；`car-monit-registry`（registry:2:5000）运行中；无残留测试容器；`/srv/compose/wsl-ha/*.yml` 全部 `docker compose config` 通过；`lakehouse-single/ha-compose.yml` 已含 rustfs 服务与 S3 环境变量。
- WSL 内存：12GB total；本轮重启一次（镜像/编译期），重启后 Redis Cluster 曾 CLUSTERDOWN 已用 136 修复；当前 kind 全组件 + 业务恢复后 available 约 1.8-2.1GB；跑 WSL Compose/kind 高负载前先 `171-kind-apps-scale.sh down`。
- 最近提交：`912933f0`（镜像治理）；此前 `ac16d340`/`6d5d0e52`/`5a8fcc6f`；本轮新增提交见 git log。

## 3. 遗留项 / 待办（按优先级）

| ID | 优先级 | 遗留项 | 现状 / 影响 | 建议动作 | 前置条件 |
|---|---|---|---|---|---|
| T1 | ~~P1~~ 已完成 | 镜像清冗余 + 按节点最小集 + 本地 registry 按需拉取 | 宿主 Docker 17.85GB→7.78GB（后新增 metrics-server/rustfs/lakehouse 重建）；节点 containerd 最小集完成；本地 registry 唯一源 | 维护：新镜像先推本地 registry；`kind load` 按节点；脚本 201/202/204/205/206/207/209 | 已完成（2027-01-01） |
| T2 | P2 | 严格物理单份/懒加载 | 仍为镜像校验/网络限制后的可选优化；新增 RustFS 811MB 已只 load 两个 worker（控制面不加载） | 如需严格 1 份物理存储：eStargz/Nydus 懒加载或 skopeo 保真复制 digest 镜像 | 架构决策/后续优化 |
| T3 | ~~P2~~ 已完成（演练单实例） | Lakehouse 存储单点 | 已切换 RustFS S3：移除 `lakehouse-warehouse` RWO PVC 与 nodeSelector，应用 Pod 可跨节点调度；仓库/媒体桶自动初始化；失败路径 SeaweedFS/MinIO 引用已从 WSL 模板与测试清理（`car-monit-lakehouse/docker-compose.yml` 仍保留历史 minio dev 示例） | 生产用 OBS/S3 或分布式 RustFS 替换演练单机 RustFS，只需改 `LAKEHOUSE_S3_*` / `LAKEHOUSE_S3_CLIENT`（见 T17） | 已完成（2027-01-01） |
| T4 | ~~P2~~ 已完成 | Lakehouse 对外暴露缺失 | `lakehouse-api` 改为 NodePort 30081（30080 已被 monitoring/kps-grafana 占用）；worker/worker2 节点 IP 上 `/healthz` 200；`/v1/status`/`/v1/schema`/`/v1/offsets`/`/v1/maintenance/plan` 200，错误鉴权 401；`/api/v1/lake/captures` 与 `/media/*` 返回语义化 503；无 Ingress 控制器，未建 Ingress | 需要域名/Ingress 时接入现有 ingress 控制器或网关；NodePort 30081 可继续用于 kind 本地访问 | 已完成（2027-01-01） |
| T5 | P2 | 演示数据 | 旧本地文件仓库目录数据随 catalog 库重建清理；新演示数据在 RustFS：topic `traffic.raw.v1` 36 条、表 `bronze.bronze_raw_event` 41 行（36 去重事件+5 次强杀窗口重放）、`car-monit-media` 空桶、CNPG `iceberg` 库/角色 | 默认保留为 RustFS S3 演示；如需彻底清理：停 lakehouse namespace 后删除 CNPG iceberg 库、Kafka topic 与 RustFS 数据目录 | 用户确认清理 |
| T6 | ~~P2~~ 已完成 | 旧 CNCF 栈对象/镜像残留 | CNCF 缩容栈镜像仅本地 registry 1 份，工作负载对象按需从 registry 拉起 | 需要时删除命名空间对象或重建 KEDA APIService | 已完成清理（2027-01-01） |
| T7 | P2 | 内存余量低 | WSL 12GB；恢复全部业务后 available 约 1.8-2.1GB，本轮曾因高负载重启一次；`171 down/restore` 与自动修复脚本 `211` 已就绪 | 不在 kind 运行期同时起 WSL Compose HA；需要长期并行时调大 `.wslconfig` memory | 机器资源允许 |
| T8 | P3 | WSL Redis 未启用 TLS | kind Redis Cluster 已用 TLS；WSL compose 单机/HA 为非 TLS | 如需与生产一致，为 redis-ha/单机增加 TLS 证书、truststore 与 mount | 需求确认 |
| T9 | P3 | Patroni 用 etcd v2 API | 镜像依赖 python-etcd，etcd 需 `--enable-v2=true` | 评估升级 Patroni etcd3 或改用其他 DCS；当前可用 | 可选升级 |
| T10 | ~~P3~~ 已完成 | Lakehouse status 偏移汇总口径 | `/v1/status` 仅取最新快照位点，多副本/重试会漏分区；已改为 `offsets_from_table` 按分区合并最近 N 个快照最大值、`latest_batch` 同口径；writer 写入时也合并上一快照 | 已验收：187 `committedOffsets=24`、24 行；192 offsets=36（Kafka 36 条）；保留已知语义：多实例并发/强杀仍可能产生重复行（见 T16） | 已完成（2027-01-01） |
| T11 | P3 | 行尾/日志归档 | `REPORT.md` 等为 CRLF；证据日志在 `D:\work\runtime-logs\...` 被 .gitignore 忽略未入库 | 如需长期留证，归档关键日志到仓库外对象存储（RustFS）或精简副本；统一 LF 可选 | 可选 |
| T12 | P3 | 脚本/配置耦合运维点 | `/srv/compose/wsl-ha` 运行配置不在 git；`172` 会覆盖生成；`/tmp/kind-app-replicas.tsv` 临时状态 | 重建 WSL 后先跑 172；保留 `/srv/compose/wsl-services/.env`（600）；提交变更记录到 REPORT | 运维时注意 |
| T13 | ~~P1~~ 已完成 | WSL 重启/宕机后的 Redis Cluster 恢复 | 本轮重启复现一次 CLUSTERDOWN 并修复；`211-post-reboot-health.sh` 已升级为自动检测 6 节点 `cluster_state`，非 ok 时自动调用 136 修复再重启 backend | WSL 重启后直接执行 `bash 211-post-reboot-health.sh` 即可 | 已完成（2027-01-01） |
| T14 | P3 | digest 引用 cilium 镜像只能本地保留 | 同前；未变 | 用 skopeo/crane 以 index 复制到本地 registry，或固定 operator 调度节点 | 后续可选 |
| T15 | P3 | worker 节点 containerd 体积 | 新增 rustfs/metrics-server/lakehouse 镜像层使 worker 磁盘略增（未重新量化） | 维护窗口做 containerd snapshot GC 或按需清理 | 低优先 |
| T16 | P3 | 多实例 ingest 强杀/再均衡重复行 | 192 强杀 ingest 期间最终表 41 行而 Kafka 事件 36 条：多进程各自维护内存去重缓存，重放窗口内重复事件未被标记 `is_duplicate`；位点摘要已修复为 36，但 Bronze append-only 语义下重复行会保留 | 如需严格去重：`seed_dedupe` 每次 rebalance 刷新/共享去重缓存，或接收 Kafka 事务/幂等生产者，或把 `dedupe_key` 去重下沉 Silver；文档已记录为已知边界 | 需求确认 |
| T17 | P2 | kind RustFS 单实例与存储 HA | RustFS 演练为单 Deployment + local-path RWO PVC（RustFS 自身仍单点）；应用层已解耦可跨节点调度；S3 客户端抽象为切换出口 | 生产环境改分布式 RustFS 或云上 OBS/S3（改 `LAKEHOUSE_S3_*` / `LAKEHOUSE_S3_CLIENT`，可选 minio 等实现）；如 kind 演示需要更高可用再评估多节点 RustFS | 生产存储选型 |
| T18 | P3 | metrics-server 镜像为本地源码构建 | 外网 `registry.k8s.io`/Docker Hub CDN 不可达，`car-monit/metrics-server:0.7.2` 由 Go 源码（codeload.github.com 可拉、goproxy.cn 可下载模块）编译装入 alpine:3.20；脚本 213 可一键重建 | 网络恢复后也可改用上游镜像；当前已可用，`kubectl top` 验收通过 | 可选 |

## 4. 建议的下一步顺序

1. **T17/T16**：生产存储选型（分布式 RustFS/云 OBS）与多实例去重边界按需处理。
2. **T5**：确认是否清理 RustFS 演示数据。
3. **T7/T8/T9/T14/T15/T18**：按需处理内存、Redis TLS、Patroni 升级、镜像体积与构建来源。
4. **T11/T12**：文档/日志整理与重建脚本复现记录。
