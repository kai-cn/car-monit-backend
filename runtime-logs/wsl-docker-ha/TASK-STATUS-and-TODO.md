<!--
@description 任务现状与遗留项清单：2027-01-01 会话 WSL Docker Compose / kind 集群全组件单机与高可用部署的完成情况、当前状态、待办/风险项。
@author Tencent Hunyuan Hy
@date 2027-01-01 19:30:00
@usage 每轮会话结束更新本文件；新会话从“遗留项”按优先级接续。
@dependencies 关联文档：runtime-logs/wsl-docker-ha/REPORT.md、runtime-logs/HANDOVER-wsl-kind-docker-compose.md、runtime-logs/wsl-image-mgmt/IMAGE-MANAGEMENT.md
-->

# 任务现状与遗留项（WSL Docker/Compose 与 kind 全组件）

## 1. 任务现状（已完成并验收）

| # | 任务 | 状态 | 部署配置 | 验收证据 / 结果 |
|---|---|---|---|---|
| 1 | kind 生产形态基础组件（Kafka/ES/Flink HA + Redis TLS + PG HA） | 完成 | `wsl-kind-cilium/k8s/{22a-kafka-ha,23a-es-ha,40a-flink-ha}.yaml` 等 | Kafka 3 KRaft（quorum 3）；ES 3 节点 green；Flink 2JM+1TM K8s HA 作业 `bfc9ac7b...` RUNNING，JM/TM 强杀恢复通过（159）；Redis 6 节点 TLS；CNPG 2/2 |
| 2 | 原 WSL Docker Compose 单机 + Kafka/ES/Flink HA Compose | 完成 | `/srv/compose/wsl-services/docker-compose.yml`；`/srv/compose/wsl-ha/{kafka-ha,es-ha,flink-single,flink-ha}-compose.yml` | 173-178：单机 Kafka/ES/Flink 通过；Kafka HA 杀 leader 后 ISR2 可读写并回 3；ES HA 杀节点可读写并恢复；Flink HA 3s 接管并从 checkpoint 恢复 |
| 3 | Redis 单机/HA + PG 单机/HA（Compose） | 完成 | `redis-ha-compose.yml` + `redis-ha/redis.conf.tpl`；`pg-ha-compose.yml` + `pg-ha/{Dockerfile,patroni.yml.tpl}` | 182/183：Redis 单机 PING/读写；6 节点 Cluster 杀主 8s 晋升、重启 6 节点 ok；184/185：PG 单机 18.7+Citus 14.2；Patroni+etcd 杀主 21s 切主无丢数据、旧点回归 replica |
| 4 | Flink CDC（OutboxRelay）Compose 单机/HA + kind 单机/HA | 完成 | `cdc-single-compose.yml` / `cdc-ha-compose.yml`；`k8s/41-flink-cdc.yaml` / `k8s/41a-flink-cdc-ha.yaml` | 189：单机 5 条 SENT(+5 偏移)；HA 杀 cdc1 后 cdc2 续传（总 +15）；190：kind 单机 +5；HA 2/2+PDB，强杀 Pod 剩余续传，总 +15，最终保持 HA |
| 5 | Lakehouse Compose 单机/HA + kind 单机/HA | 完成 | `lakehouse-single-compose.yml` / `lakehouse-ha-compose.yml`（+nginx）；`k8s/50-lakehouse-common.yaml` + `50-lakehouse-single.yaml` / `50-lakehouse-ha.yaml`；镜像构建 181g/194 | 186：12 条→`committedOffsets=12`/12 行/1 snapshot；187：HA 杀 api1/ingest1 仍处理，24 行；192：kind 单机 12 行→HA 2/2×3+3 PDB，杀 ingest/api Pod 后 36 行、healthz 200，pyiceberg 扫描 36 行 |
| 6 | 镜像副本盘点与单副本方案 | 完成分析（未执行清理） | `wsl-image-mgmt/195~199` + `IMAGE-MANAGEMENT.md` | 宿主 Docker 63 镜像/17.85GB（可回收 9.13GB）；kind 节点 containerd 15/17/19GB；镜像 4 份成因与方案 A/B 已文档化 |
| 7 | 记忆/交接文档 | 完成 | `.workbuddy/memory/2027-01-01.md`、`.workbuddy/memory/MEMORY.md`、`runtime-logs/HANDOVER-wsl-kind-docker-compose.md`、本文件 | 已推送（commit 见 git log；本轮文档提交随本次推送） |

## 2. 当前运行态快照（2027-01-01 收尾）

- kind（context `kind-cilium-lab`）：
  - `car-monit`：Kafka HA 3/3、ES HA 3/3 green、Flink HA JM2+TM1（作业 RUNNING 7 running + 1 finished）、CNPG 2/2、Redis Cluster 6/6、api/backend/front/search-sync 1/1；CDC HA 2/2 + PDB（healthy 2/1）。
  - `lakehouse`：iceberg-rest 2/2、ingest 2/2、api 2/2，3 个 PDB，PVC Bound；`/v1/status` 正常（最近记录 committed_offsets=31、snapshots=4、pyiceberg 扫描 36 行）。
- WSL Docker：单机 `kafka4.4/es9/cmt-pg18/og7/redis-single/mosquitto` 均为停止基线（`cd /srv/compose/wsl-services && docker compose up -d ...` 可起）；`/srv/compose/wsl-ha/*.yml` 全部 `docker compose config` 通过；无残留测试容器；`car-monit-registry`（registry:2:5000）运行中。
- WSL 内存：12GB total，恢复业务后 available 约 1.4-1.5GB（swap 可用）；kind 业务占大部分；跑 WSL Compose/kind 高负载前先 `171-kind-apps-scale.sh down`。
- 最近提交：`6d5d0e52`（镜像管理文档）；此前 `5a8fcc6f`、`e6036ff1`、`6b3d60fe`（均已推送 `origin/master`）。

## 3. 遗留项 / 待办（按优先级）

| ID | 优先级 | 遗留项 | 现状 / 影响 | 建议动作 | 前置条件 |
|---|---|---|---|---|---|
| T1 | P1 | 镜像 4 份副本去重/清理未执行 | 宿主 Docker 17.85GB（可回收 9.13GB）；kind 3 节点 containerd 15/17/19GB；控制面仍含全部业务镜像；lakehouse 镜像 3 节点都有；本地 registry 未接入 kind 网络 | 按 `IMAGE-MANAGEMENT.md` 方案 A：清理未用镜像（控制面业务镜像全清、宿主 Docker 清 CNCF/旧 tag）；lakehouse 镜像仅留 worker；把 `car-monit-registry` 接入 kind 网络 + 配 certs.d 镜像源按需拉取；以后 `kind load --nodes` 指定节点 | 删除镜像前需用户确认；清理时保留 pause:3.10/local-path-helper/CNI/当前 Pod 与 init 镜像/compose 需要镜像 |
| T2 | P1 | 物理"只保留 1 份"需要改运行时 | 当前 kindest/node 仅 overlayfs，无 stargz/nydus；3 节点运行同一镜像必然 N 份本地层 | 如需严格 1 份：自定义 kindest/node 集成 eStargz/Nydus 懒加载 + 本地 registry；或日常改单节点 kind，3 节点仅用于 HA 验收；或迁到宿主共享 containerd 的 k8s | 架构决策/资源允许 |
| T3 | P2 | Lakehouse 存储单点 | kind 用 local-path RWO PVC + 固定 `cilium-lab-worker`，节点故障不可用；Compose 用宿主共享目录；MinIO 镜像拉不到，SeaweedFS 3.80 aws-chunked 损坏未解决 | 生产化改 S3/MinIO（或对象存储）+ RWX；kind 用多节点可共享 RWX/PVC 或外部 S3；同步删除/改造失败路径的 useSeaweedFS 脚本引用 | 需要可用对象存储镜像或网络 |
| T4 | P2 | Lakehouse 对外暴露缺失 | 仅 ClusterIP Service（8080/8181），未建 Ingress/NodePort；验收通过 `kubectl exec`/端口转发完成 | 需要时补 Ingress/NodePort 或 port-forward 运维说明；`/v1/query`/媒体等未验收接口补测试 | 确定访问方式 |
| T5 | P2 | kind 内 Lakehouse 演示数据未清 | `traffic.raw.v1` topic（RF3/6 分区，36 条样本）、CNPG `iceberg` 库/角色、`bronze.bronze_raw_event` 36 行、warehouse 文件和 `lakehouse` 命名空间数据；`search-sync-v2-trail` Kafka 测试消息（CDC 测试行已删） | 决定保留为演示或执行清理（停命名空间或删表/删 topic/删库）；清理前确认无下游使用 | 用户确认 |
| T6 | P2 | 旧 CNCF 栈对象/镜像残留 | 之前缩容到 0 的 grafana/loki/keda/argocd/kyverno/otel/prometheus 等对象与镜像仍在集群磁盘/宿主 Docker；KEDA APIService 已删除（v1beta1.external.metrics.k8s.io） | 决定删除这些命名空间/工作负载与镜像，或明确保留并记录恢复方法；避免继续计入 4 份镜像浪费 | 用户确认保留/删除策略 |
| T7 | P2 | 内存余量低 | WSL 12GB；kind 核心+CDC HA+Lakehouse HA+业务恢复后 available ~1.4-1.5GB，swap 有占用风险 | 不在 kind 运行期同时起 WSL Compose HA；测试统一走 `171 down/restore`；若长期并行需给 WSL 扩容（.wslconfig memory） | 机器资源允许 |
| T8 | P3 | WSL Redis 未启用 TLS | kind Redis Cluster 已用 TLS（JKS truststore）；WSL compose 单机/HA 为非 TLS（192.168/13 网段） | 如需与生产一致，为 redis-ha/单机增加 TLS 证书、客户端 truststore 与 compose 挂载 | 需求确认 |
| T9 | P3 | Patroni 用 etcd v2 API | 镜像 `car-monit/patroni-pg18:1.0` 依赖 python-etcd，etcd 需 `--enable-v2=true`（3.5.15 支持但属弃用特性） | 评估升级 Patroni `etcd3`（gRPC）或改用其他 DCS；当前可用 | 可选升级 |
| T10 | P3 | Lakehouse status 偏移汇总口径 | `/v1/status` committedOffsets 合计曾为 23/31，而 pyiceberg 扫描为 24/36（多实例 ingest 下偏移状态按实例记录，非丢数据） | 调整 status 聚合或文档说明；数据完整性以 pyiceberg 扫描为准 | 低优先 |
| T11 | P3 | 行尾/日志归档 | `REPORT.md` 等文件为 CRLF 提示；证据日志在 `D:\work\runtime-logs\...` 被 .gitignore 忽略未入库 | 如需长期留证，归档关键日志到仓库外对象存储或精简副本；行尾统一 LF 可选 | 可选 |
| T12 | P3 | 脚本/配置耦合运维点 | `/srv/compose/wsl-ha` 运行配置（含 `.env` 引用/生成文件）不在 git；`172` 会覆盖生成；`/tmp/kind-app-replicas.tsv` 状态临时 | 重建 WSL 后先跑 172；保留 `/srv/compose/wsl-services/.env`（600）与 `.bak.20270102`；提交变更时记录到 REPORT | 运维时注意 |

## 4. 建议的下一步顺序

1. **确认 T1/T6**：确认后可执行镜像清理（先 dry-run 生成删除清单与预计释放空间，再分批删除并复跑 193/180 验证集群健康），并配置本地 registry 接入 kind 网络。
2. **T3/T4**：Lakehouse 生产化（对象存储 + 对外暴露）。
3. **T5**：清理或保留演示数据并补充说明。
4. **T7-T12**：按需处理内存、Redis TLS、Patroni 升级与文档/日志整理。
