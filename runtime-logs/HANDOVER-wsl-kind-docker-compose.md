<!--
@description 交接文档：2027-01-01 会话完成 WSL Docker Compose / kind 集群全组件单机与高可用部署、实机验收、镜像管理与后续交接入口。
@author Tencent Hunyuan Hy
@date 2027-01-01 23:40:00
@usage 新会话先读本文件 → runtime-logs/TASK-STATUS-wsl-kind-docker-compose.md（任务现状/遗留项）→ runtime-logs/wsl-docker-ha/REPORT.md（验收细节）。
@dependencies WSL openEuler-24.03-LTS-SP4、Docker/Compose、kind 集群 cilium-lab；凭据均由 /srv/compose/wsl-services/.env 或 k8s Secret 提供，不在文档中记录。
-->

# 交接文档：WSL Docker/Compose 与 kind 全组件部署（2027-01-01）

## 1. 环境与入口

- 工作树：Windows `D:\work\IdeaProjects\car-monit-backend-new`（bookmark 分支 `master`），所有脚本/文档在 `runtime-logs/`；`D:\work\runtime-logs` 是指向 `runtime-logs` 的 junction。
- 运行环境：WSL `openEuler-24.03-LTS-SP4`（12GB 内存 / 6 CPU）；kind 集群名 `cilium-lab`（context `kind-cilium-lab`），3 节点：`cilium-lab-control-plane`（有 `node-role.kubernetes.io/control-plane:NoSchedule` 污点）、`cilium-lab-worker`、`cilium-lab-worker2`，Cilium CNI。
- 远程同步：backend 仓库 `kai-cn/car-monit-backend` `master`，本地提交后使用 `python3 runtime-logs/push-with-cached-token.py <repo> master` 推送（HTTPS 偶尔 SSL error，重试即可）。
- 凭据：WSL 单机 compose 从 `/srv/compose/wsl-services/.env`（600）注入；kind 集群敏感值在 Secret `car-monit-env` / `lakehouse-catalog-db`；本文与仓库不保存明文中转值。

## 2. 当前运行状态（2027-01-01 收尾）

### 2.1 kind 集群（namespace `car-monit`）

| 组件 | 对象 | 状态 |
|---|---|---|
| Kafka 4.4.0 HA | StatefulSet `kafka-ha`（3 节点 KRaft，PVC 3Gi/节点，RF3/minISR2/unclean=false） | 3/3 Running；quorum 3 voters |
| ES 9.5.7 HA | StatefulSet `es-ha`（3 节点 master+data，PVC 4Gi/节点，heap 384m，security/ML 关闭） | 3/3 Running；`_cluster/health` green、3 节点 |
| Flink 2.2.1 HA | `flink-jobmanager`×2 + `flink-taskmanager`×1，ConfigMap `car-monit-flink-cluster-config-map` 选主，共享 PVC 5Gi | Job `bfc9ac7b...` RUNNING（7 running + 1 bootstrap finished） |
| PG HA | CNPG `car-monit-pg-ha`（2 实例，服务 `car-monit-pg-ha-rw:5432`） | 2/2 Running |
| Redis Cluster + TLS | StatefulSet `redis-cluster` 6 节点（0-5） | 6/6 Running；TLS 客户端 JKS 已配置 |
| 应用 | api/backend/front/flink-search-sync 各 1 副本 | 全部 1/1 Running |
| Flink CDC（OutboxRelay） | `car-monit-flink-cdc`（`k8s/41a-flink-cdc-ha.yaml`，2 副本 + podAntiAffinity + PDB） | 2/2 Running，PDB healthy 2/1 |
| 镜像/数据 | `car-monit-kafka:9092`、`car-monit-pg-ha-rw:5432`、Kafka topic `traffic.raw.v1`（RF3，6 分区） | 正常 |
| metrics-server | `kube-system/metrics-server`（`car-monit/metrics-server:0.7.2`，`k8s/00-metrics-server.yaml`，`--kubelet-insecure-tls`） | 1/1 Running；APIService `v1beta1.metrics.k8s.io` Available=True，`kubectl top` 正常 |

### 2.2 kind 集群（namespace `lakehouse`，RustFS S3）

| 对象 | 配置 | 状态 |
|---|---|---|
| `rustfs` | `rustfs/rustfs:latest`（Deployment 1 副本 + PVC `rustfs-data` 5Gi + Service 9000/9001；initContainer 修正 local-path 属主 10001），桶 `lakehouse` / `car-monit-media` | 1/1；`/data` 有 warehouse 对象（113 文件） |
| `lakehouse-iceberg-rest` | `tabulario/iceberg-rest:1.6.0`，replicas=2，JDBC Catalog 指向 CNPG 库 `iceberg`（角色 `iceberg`），warehouse `s3://lakehouse/warehouse` + `S3FileIO`/`CATALOG_S3_ENDPOINT=http://rustfs:9000`；无 nodeSelector/PVC | 2/2 |
| `lakehouse-ingest` | `car-monit-lakehouse:kind`，replicas=2，args `ingest`，initContainer `bootstrap`（自动确保 S3/media 桶），Kafka 组 `lakehouse-archive-v1` | 2/2 |
| `lakehouse-api` | `car-monit-lakehouse:kind`，replicas=2，args `serve`，initContainer `wait-table`，`/healthz` `/readyz` `/v1/status` `/metrics`；Service NodePort **30081**（30080 被 kps-grafana 占用） | 2/2；节点 IP:30081 可达 |
| PDB | 以上三类各一个 `minAvailable: 1` | 生效 |
| 数据 | 表 `bronze.bronze_raw_event` 41 行（Kafka 事件 36 + 强杀窗口重放重复 5，`committedOffsets=36`、snapshots=5） | 演示/测试数据，默认保留 |

> 说明：warehouse 已从本地文件 + RWO PVC + 固定 worker 节点切到 RustFS S3，应用 Pod 可跨 worker/worker2 调度；RustFS 演练为单副本（生产应换分布式 RustFS/云 OBS，仅改 `LAKEHOUSE_S3_*`/`LAKEHOUSE_S3_CLIENT`）。S3 访问经 `lakehouse.storage.s3` 抽象（boto3 默认、minio 可选可切换）。

### 2.3 WSL Docker / Compose

- 单机运行栈已停在基线（仅 `car-monit-registry` 在跑；kind 节点容器属于集群）：
  - `/srv/compose/wsl-services/docker-compose.yml`：服务 `elasticsearch`（容器名 `es9`，9.5.7，host 9200，数据 `/srv/es/data`）、`kafka`（`kafka4.4`，4.4.0 KRaft 单机，host 9092，数据 `/srv/kafka/data`）、`pg18`（`cmt-pg18`，PG 18.7+Citus 14.2，5433，数据 `/srv/pg18/data`）、`og7`（openGauss 7.0.0，5432）、`mosquitto`、`redis`（`redis-single`，8.2，6379）；`legacy` profile 保留 mysql8.0（3307）/openGauss3。
  - 已修复容器名漂移：compose 中 `kafka4.0→kafka4.4`、`es7→es9`；历史手工 `es9` 已删除并由 compose 同名重建（数据保留）；重复 `cmt-pg18-citus-old` 已删除；备份 `/srv/compose/wsl-services/docker-compose.yml.bak.20270102`。
- 新增 `/srv/compose/wsl-ha/`（模板源在 `runtime-logs/wsl-docker-ha/compose/`，由 172 脚本同步/生成运行配置；生成运行文件不入库）：
  - `kafka-ha-compose.yml`：3 节点 KRaft，host 网络 broker 19092/19094/19096，controller 19093/19095/19097；数据 `/srv/compose/wsl-ha/kafka-ha/node{1,2,3}`；heap `-Xms192m -Xmx384m`。
  - `es-ha-compose.yml`：3 节点，host 网络 HTTP 19200/19201/19202，transport 19300/19301/19302，heap 256m。
  - `flink-single-compose.yml` + `flink-single-config.yaml`：1 JM + 1 TM，host REST 18081，镜像 `car-monit/flink-tools:kind-ha`。
  - `flink-ha-compose.yml` + `flink-ha-config.yaml`：3 ZooKeeper + 2 JM（18081/18082）+ 1 TM；ZooKeeper HA latch `/flink/car-monit-flink-wsl/leader/latch`；共享 `/srv/compose/wsl-ha/flink-ha/data`。
  - `redis-ha-compose.yml` + `redis-ha/redis.conf.tpl`：6 节点 Cluster（7000-7005，bus 17000-17005）。
  - `pg-ha-compose.yml` + `pg-ha/Dockerfile` + `patroni.yml.tpl`：3 etcd（`quay.io/coreos/etcd:v3.5.15`，`--enable-v2=true`）+ 3 Patroni（镜像 `car-monit/patroni-pg18:1.0`，PG host 15441-15443，REST 18011-18013）。
  - `lakehouse-single-compose.yml` / `lakehouse-ha-compose.yml` + `lakehouse/nginx-lb.conf`：**RustFS** + Kafka + PG18 + Iceberg REST（warehouse `s3://lakehouse/warehouse`）+ ingest/api，HA 各 2 副本 + Nginx（18088→api、18181→catalog，`resolver 127.0.0.11` 动态解析）；契约/注册表/样本由 172 准备到 `/srv/compose/wsl-ha/lakehouse/`，RustFS 数据目录 `/srv/compose/wsl-ha/rustfs/{data,ha-data}`（属主 10001）。
  - `cdc-single-compose.yml` / `cdc-ha-compose.yml`：`car-monit/flink-cdc:kind`，host 网络直连 WSL 单机 Kafka(9092)/PG18(5433)，`--mode=outbox --batch=50`；HA 为 2 实例（`SKIP LOCKED`）。
- 镜像构建脚本：`181e-build-pg-ha-image.sh`（Patroni 镜像）、`181g-build-lakehouse-image.sh`（`car-monit-lakehouse:1.0.0`，含 boto3/S3 抽象）、`194-build-and-load-kind-lakehouse-image.sh`（`car-monit-lakehouse:kind` + kind load `tabulario/iceberg-rest:1.6.0`）、`213-install-metrics-server.sh`（Go 源码构建 `car-monit/metrics-server:0.7.2` 并 apply `00-metrics-server.yaml`）、`214-prepare-rustfs-image.sh`（拉取/加载 `rustfs/rustfs:latest` 到两个 worker）。
- 内存约束：WSL 12GB；跑 WSL Compose/kind 大负载验收前先执行 `171-kind-apps-scale.sh down`（临时把 kind 的 api/backend/front/flink-cdc/flink-search-sync 缩到 0），结束后 `171-kind-apps-scale.sh restore`。本轮 WSL 又重启一次，业务全部恢复，available 约 1.8-2.1GB。
- 镜像治理（2027-01-01 已落地，详见 `wsl-image-mgmt/IMAGE-MANAGEMENT.md` 第 6 节）：
  - 本地 registry `car-monit-registry:5000` 已接入 `kind` 网络；`/srv/car-monit/kind/certs.d/{docker.io,quay.io,ghcr.io,registry.k8s.io,reg.kyverno.io,public.ecr.aws,k8s.m.daocloud.io,docker.1ms.run}/hosts.toml` 已配置本地 registry 优先（备份 `certs.d.bak.<ts>`）；node 按需拉取已实证（kubelet 从 registry 拉 alpine 510ms）。
  - 46 个集群工作负载镜像已推本地 registry（47 repos/4.7GB）；3 个 digest 引用 cilium 镜像保留节点本地副本（Docker push 单架构 digest 与 index digest 不一致）。
  - 节点按最小集清理：control-plane 15→1.5GB（37→10 images）、worker 17→11GB（47→14）、worker2 19→4.7GB（50→17）；宿主 Docker 63→23 images、17.85→7.78GB（仅保留 WSL compose 引用镜像 + `python:3.12-slim` + 运行中容器镜像 + kindest/node + registry:2）。
  - CNCF 缩容栈镜像（grafana/loki/keda/argocd/kyverno/dex/prometheus/otel 等）宿主与 3 节点均 0 份、仅本地 registry 1 份；需要时从 registry 拉起。
  - 注意：WSL 重启后 Redis Cluster 可能出现 CLUSTERDOWN（旧 nodes.conf 地址失效）；直接执行 `wsl-image-mgmt/211-post-reboot-health.sh`，其中会自动检测并调用 `136-repair-cluster-meet.sh` 修复后再重启 backend（T13 已收口）。

## 3. 资产索引

### 3.1 文档
| 文件 | 内容 |
|---|---|
| `runtime-logs/wsl-docker-ha/REPORT.md` | 完整验收报告：Flink/Kafka/ES 生产集群；WSL Compose 单机/HA（Kafka/ES/Flink/Redis/PG/CDC/Lakehouse）结果、排障、复跑命令 |
| `runtime-logs/wsl-docker-ha/TASK-STATUS-and-TODO.md` | 任务现状与遗留项清单（优先级/影响/建议动作） |
| `runtime-logs/wsl-image-mgmt/IMAGE-MANAGEMENT.md` | 镜像 4 份副本盘点、单副本/最小副本方案、命令 |
| `runtime-logs/HANDOVER-wsl-kind-docker-compose.md` | 本交接文档 |
| `.workbuddy/memory/2027-01-01.md` | 本会话工作记忆（由 `sync_memory.py` 可同步为跨 Agent 记忆） |
| `.workbuddy/memory/MEMORY.md` | 长期笔记/最新交接索引 |
| `docs/WSL-共享开发环境说明.md` | WSL 共享环境说明（已更新容器名与 Compose 模板说明） |

### 3.2 脚本（`runtime-logs/wsl-docker-ha/`）
| 编号 | 作用 |
|---|---|
| 170 | 环境/kind 集群状态基线盘点 |
| 171 | kind 业务 Deployment 缩容/恢复（`down|restore|show`，状态存 `/tmp/kind-app-replicas.tsv`） |
| 172 | 同步 compose/配置到 `/srv/compose/wsl-ha`、创建数据目录、生成 Redis/Patroni/连接/契约等运行文件、编译 `smoke.jar` |
| 173-178 | Kafka/ES/Flink 单机与 HA Compose 验收 |
| 180 | 首轮终检（Kafka/ES/Flink kind 健康 + WSL compose 校验） |
| 181e / 181g | 构建 Patroni 镜像 / Lakehouse 1.0.0 镜像 |
| 182-185 | Redis 单机/HA、PG 单机/HA Compose 验收 |
| 186-187 | Lakehouse 单机/HA Compose 验收 |
| 189 | Flink CDC 单机/HA Compose 验收 |
| 190 | kind CDC 单机→HA 验收（应用 41/41a，插 outbox 行验 SENT+Kafka 偏移） |
| 191 | 由 `50-lakehouse-single.yaml` 生成 `50-lakehouse-ha.yaml`（副本 2 + PDB） |
| 192 | kind Lakehouse 单机→HA 验收（建 iceberg 库、生产样本、杀 Pod 验证、扫描 36 行） |
| 193 | 最终状态复核（CDC HA、Lakehouse HA、核心组件、compose config、停止 WSL 单机容器） |
| 194 | 构建 `car-monit-lakehouse:kind` 并 kind load 两个 Lakehouse 镜像 |

### 3.3 kind 清单（`runtime-logs/wsl-kind-cilium/k8s/` 新增）
- `41a-flink-cdc-ha.yaml`：CDC HA（2 副本 + podAntiAffinity + PDB minAvailable 1）。
- `50-lakehouse-common.yaml`：ns `lakehouse`、ConfigMap `lakehouse-env`、Secret `lakehouse-catalog-db`、PVC `lakehouse-warehouse`、Service `iceberg-rest` / `lakehouse-api`。
- `50-lakehouse-single.yaml` / `50-lakehouse-ha.yaml`：Iceberg REST、ingest、api 各 1/2 副本 + PDB（HA）；Pod 设 `enableServiceLinks: false`、`runAsUser: 0`、initContainer `bootstrap`/`wait-table`。

### 3.4 镜像管理脚本（`runtime-logs/wsl-image-mgmt/`）
- `195-image-inventory.sh`、`196-image-usage-analysis.sh`、`197-required-images.sh`、`198-probe-node-config.sh`、`199-node-pods-images.sh`。

## 4. 常用操作与复跑

```bash
# 1) 准备/同步 WSL HA 配置（含生成 redis.conf/patroni.yml/nginx-lb.conf、契约、冒烟 jar）
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/172-prepare-wsl-compose.sh

# 2) 原单机 compose 服务（用完可 stop 回基线）
cd /srv/compose/wsl-services
docker compose -p wsl-services up -d kafka elasticsearch pg18 redis
docker compose -p wsl-services stop kafka elasticsearch pg18 redis

# 3) WSL HA 单栈手工起停（示例）
docker compose -p wsl-kafka-ha -f /srv/compose/wsl-ha/kafka-ha-compose.yml up -d
docker compose -p wsl-redis-ha -f /srv/compose/wsl-ha/redis-ha-compose.yml up -d
docker compose --env-file /srv/compose/wsl-services/.env -p wsl-cdc-ha -f /srv/compose/wsl-ha/cdc-ha-compose.yml up -d
docker compose -p wsl-lakehouse-ha -f /srv/compose/wsl-ha/lakehouse-ha-compose.yml up -d
# 停止并清临时数据：对应脚本自带 down/-v；手工停用 docker compose -p <proj> -f <file> down [-v]

# 4) kind 切换 & 验收
# Kafka HA/单机：k8s/22a-kafka-ha.yaml / 22-kafka.yaml（144-kafka-mode.sh ha|single）
# ES  HA/单机：k8s/23a-es-ha.yaml / 23-es.yaml（147-es-mode.sh ha|single）
# Flink HA：k8s/40a-flink-ha.yaml（155/156/158/159）
# CDC：k8s/41-flink-cdc.yaml（单机） / k8s/41a-flink-cdc-ha.yaml（HA）
# Lakehouse：k8s/50-lakehouse-common.yaml + 50-lakehouse-single.yaml | 50-lakehouse-ha.yaml

# 5) 批量验收（低内存环境前置 171 down / 后置 restore）
bash .../wsl-docker-ha/171-kind-apps-scale.sh down
bash .../wsl-docker-ha/173-kafka-single-test.sh   # 174 ES 175 KafkaHA 176 ESHA 177 FlinkSingle 178 FlinkHA
bash .../wsl-docker-ha/182-redis-single-test.sh  # 183 RedisHA 184 PG 185 PGHA
bash .../wsl-docker-ha/186-lakehouse-single-test.sh  # 187 LakehouseHA 189 CDC
bash .../wsl-docker-ha/190-kind-cdc-test.sh      # 192 kind Lakehouse
bash .../wsl-docker-ha/171-kind-apps-scale.sh restore
bash .../wsl-docker-ha/193-final-verify-state.sh
```

> 证据日志：`D:\work\runtime-logs\wsl-docker-ha\*.log`（被 .gitignore 忽略，仅本机保留）；报告中的数字均来自这些日志。

## 5. 关键排障经验（勿重复踩坑）

1. **Flink 2.x 配置键**：checkpoint 用 `execution.checkpointing.storage/dir/savepoint-dir`；`state.checkpoints.directory` 不会生效且提交报缺 `execution.checkpointing.dir`。
2. **Kafka HA 容器内存**：`Kafka_HEAP_OPTS` 需 `-Xms192m -Xmx384m`（160m 会 heap OOM，BatchMemoryPool.tryAllocate）。
3. **Flink 细粒度内存**：TM 不要用 `taskmanager.memory.process.size`，须显式框架/任务堆、off-heap、managed、network、metaspace、jvm-overhead（见 `flink-ha-config.yaml`）。
4. **K8s Service 环境变量冲突**：Service 名 `lakehouse-api` 注入 `LAKEHOUSE_API_PORT=tcp://...`，Pod 必须 `enableServiceLinks: false`。
5. **Stale APIService**：`v1beta1.external.metrics.k8s.io`（KEDA 残留）会让 namespace 卡 Terminating；可删除该 APIService。
6. **Lakehouse 对象存储**：SeaweedFS 3.80 S3 对 Java S3FileIO 的 aws-chunked 上传会把 chunk 头写入对象，pyiceberg 报 `SystemError: Negative size`；MinIO 镜像本机拉不到；故 Compose/kind 都用本地文件 warehouse（kind 用 RWO PVC+固定节点）。
7. **Patroni/etcd**：镜像需 `python-etcd` 且 etcd 需 `--enable-v2=true`；PG18 数据卷挂 `/var/lib/postgresql`；切换/选主在脚本 185 验证（21s）。
8. **Lakehouse 样本**：`sample` 生成 JSONL 包装 `{topic,partition,offset,value}`，发 Kafka 需取 `.value`；`--per-source N` 产物以 `-0/-1/...` 后缀区分 eventId；改 payload 必须重算 payloadHash，否则 DQ-003 拒收。
9. **控制面污点**：`cilium-lab-control-plane` 有 NoSchedule 污点，业务 Pod 只在两个 worker 调度。
10. **镜像副本**：host Docker + 3 节点 containerd 各一份 = 4 份；`kind load` 默认全节点；节点 containerd du 大于 crictl 镜像大小之和（blob+快照）；详见 `IMAGE-MANAGEMENT.md`。
11. **本地 registry 镜像源**：修改 `/srv/car-monit/kind/certs.d/<host>/hosts.toml` 后 containerd 动态生效；镜像推本地 registry 时必须按 registry 源规范化路径（docker.io → `library/` 或原 namespace，其它 host 去掉主机名）。新增工作负载镜像后先 `202` 推送或手动按同规则 push；`digest` 引用的镜像不要依赖 registry digest 拉取（Docker push 会改 manifest digest）。
12. **WSL 重启后 Redis CLUSTERDOWN**：6 节点 Pod 重启后集群状态可能 fail，先跑 `136-repair-cluster-meet.sh` 恢复，再删除 backend Pod 重启；否则 backend 因 Redis CLUSTERDOWN CrashLoop。
13. **kind 节点旧镜像 content 缺失**：部分旧镜像（如早期 CNCF 栈、coredns 等）在节点 containerd 中 `ctr images export` 会报 content digest not found（只有快照/运行实例）；不要依赖节点导出，统一从上游/`k8s.m.daocloud.io`（registry.k8s.io 镜像源）拉取再 push 到本地 registry。

## 6. 交接提示（下一步从这里继续）

- 先读 `runtime-logs/TASK-STATUS-wsl-kind-docker-compose.md` 的遗留项表：
  - **待确认后执行**：镜像 4 份去重/清理（方案 A）、本地 registry 接入 kind 网络；控制面业务镜像清理；旧 CNCF 栈对象/镜像处置。
  - **生产化改进**：Lakehouse warehouse 改 S3/MinIO（+RWX）、对外暴露（Ingress/NodePort）、演示数据清理、查询接口验收。
  - **可选增强**：WSL Redis TLS、Patroni etcd3(gRPC)、交付环境内存扩容（当前 available 仅约 1.5GB）。
- 当前工程状态：kind 核心组件与 CDC HA、Lakehouse HA 均运行中；WSL 单机 compose 服务已停止但配置可用；仓库工作树干净（最近提交 `6d5d0e52`）。
