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
- WSL 内存：12GB total；镜像治理过程中 WSL 曾无响应并重启（Docker/kind/集群已恢复），重启后 available 约 2.2GB；跑 WSL Compose/kind 高负载前先 `171-kind-apps-scale.sh down`。
- 镜像治理后存储：宿主 Docker Images 23（多 tag 别名）/7.78GB（清理前 17.85GB）；节点 containerd control-plane 1.5GB、worker 11GB、worker2 4.7GB（清理前 15/17/19GB）；本地 registry 47 repos / 4.7GB，作为按需拉取唯一镜像源（certs.d mirror 已配置）；CNCF 缩容栈仅 registry 1 份。
- 最近提交：`6d5d0e52`（镜像管理文档）；此前 `5a8fcc6f`、`e6036ff1`、`6b3d60fe`（均已推送 `origin/master`）。

## 3. 遗留项 / 待办（按优先级）

| ID | 优先级 | 遗留项 | 现状 / 影响 | 建议动作 | 前置条件 |
|---|---|---|---|---|---|
| T1 | ~~P1~~ 已完成 | 镜像清冗余 + 按节点最小集 + 本地 registry 按需拉取 | 宿主 Docker 17.85GB→7.78GB（镜像 23 个，保留 compose/运行中/构建基础）；节点 containerd：control-plane 15GB→1.5GB、worker 17GB→11GB、worker2 19GB→4.7GB；本地 registry 47 repos/4.7GB 作为唯一源，`car-monit-registry` 已接入 kind 网络并配置 8 个 registry 的 certs.d mirror；cluster 内 kubelet 按需拉取实测通过（alpine 从 registry 拉取 510ms） | 维护：新镜像应先推本地 registry；`kind load` 改为按节点 `--nodes`；需要扩容/重建节点时直接从 registry 拉取（非 digest 引用镜像已全部入库）；脚本 201/202/204/205/206/207/209 | 已完成（2027-01-01） |
| T2 | P2 | 严格物理单份/懒加载 | 已达成：CNCF 缩容栈镜像仅本地 registry 1 份（宿主与 3 节点 0 份）；运行中负载每个运行节点仍需本地层。digest 引用的 3 个 cilium 镜像因 Docker push 单架构 digest≠index digest，无法走 registry digest 拉取 | 如需严格 1 份物理存储：自定义 kindest/node 集成 eStargz/Nydus 懒加载 + 本地 registry；或日常单节点 kind；cilium digest 镜像可继续保留节点副本或改用 skopeo/crane 保真复制 manifest index | 架构决策/后续优化 |
| T3 | P2 | Lakehouse 存储单点 | kind 用 local-path RWO PVC + 固定 `cilium-lab-worker`，节点故障不可用；Compose 用宿主共享目录；MinIO 镜像拉不到，SeaweedFS 3.80 aws-chunked 损坏未解决 | 生产化改 S3/MinIO（或对象存储）+ RWX；kind 用多节点可共享 RWX/PVC 或外部 S3；同步删除/改造失败路径的 useSeaweedFS 脚本引用 | 需要可用对象存储镜像或网络 |
| T4 | P2 | Lakehouse 对外暴露缺失 | 仅 ClusterIP Service（8080/8181），未建 Ingress/NodePort；验收通过 `kubectl exec`/端口转发完成 | 需要时补 Ingress/NodePort 或 port-forward 运维说明；`/v1/query`/媒体等未验收接口补测试 | 确定访问方式 |
| T5 | P2 | kind 内 Lakehouse 演示数据未清 | `traffic.raw.v1` topic（RF3/6 分区，36 条样本）、CNPG `iceberg` 库/角色、`bronze.bronze_raw_event` 36 行、warehouse 文件和 `lakehouse` 命名空间数据；`search-sync-v2-trail` Kafka 测试消息（CDC 测试行已删） | 决定保留为演示或执行清理（停命名空间或删表/删 topic/删库）；清理前确认无下游使用 | 用户确认 |
| T6 | ~~P2~~ 已完成 | 旧 CNCF 栈对象/镜像残留 | CNCF 栈镜像（grafana/loki/keda/argocd/kyverno/dex/prometheus/otel 等）已从宿主与 3 节点清除，仅在本地 registry 保留 1 份；缩容到 0 的 CNCF 工作负载对象仍存在，需要时 Pod 会从 registry 拉起（镜像源已生效）；KEDA APIService 已删除 | 如需彻底清理可删除对应命名空间/工作负载对象；如需重新启用需保证本地 registry 可达并重建 KEDA APIService | 已完成清理（2027-01-01） |
| T13 | P1 | WSL 重启/宕机后的 Redis Cluster 恢复 | WSL 重启后 6 节点 Redis 出现 `CLUSTERDOWN`，导致 backend CrashLoop；已用 `wsl-kind-cilium/136-repair-cluster-meet.sh` 重做 MEET 恢复（3 主 3 从 ok）；若再次重启 WSL 可能复现 | WSL 重启后先查 Redis CLUSTER INFO，fail 时执行 136 修复再重启 backend；长期可排查持久化 nodes.conf 与节点 IP 变化策略 | 运维注意 |
| T14 | P3 | digest 引用 cilium 镜像只能本地保留 | `quay.io/cilium/cilium`、`cilium-envoy` 全节点保留，`operator-generic` 仅当前节点有小副本；若 operator 被调度到无本地镜像节点，用 digest 从本地 registry 拉取会失败（fallback 外部 quay 需网络） | 用 skopeo/crane 以 index 方式复制到本地 registry，或固定 operator 调度节点/提前在双 worker 保留副本 | 后续可选 |
| T15 | P3 | worker 节点 containerd 仍 11GB | 其中 content 4.0GB + overlayfs snapshots 6.2GB，含运行镜像解压层，属按节点最小集后的正常残留；如需进一步压缩可在维护窗口做 containerd snapshot GC 或减少 worker 负载 | 低对低优先 |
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
