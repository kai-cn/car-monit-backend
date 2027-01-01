<!--
@description Flink/Kafka/ES 生产集群（Kind）落地情况报告 + WSL Docker/Compose 单机与集群实机验收记录与可复用部署配置说明。
@author Tencent Hunyuan Hy
@date 2027-01-02 12:15:00
@usage 报告与实机证据；复跑测试见同目录 170~180 脚本，部署模板见 compose/ 与 WSL /srv/compose/wsl-ha。
@dependencies WSL openEuler 24.03 LTS-SP4、Docker/Compose、kind 集群 kind-cilium-lab（namespace car-monit）
-->

# Flink / Kafka / ES 生产集群落地与 WSL Docker/Compose 实机验收报告

> 采集时间：2027-01-02
> 环境：Windows 11 + WSL2 `openEuler-24.03-LTS-SP4`（12GB 内存 / 6 CPU），宿主 Docker 25+ / docker compose；
> 生产形态实验集群：kind `kind-cilium-lab`（1 control-plane + 2 worker，Cilium CNI，namespace `car-monit`）。

## 1. Flink / Kafka / ES 生产集群落地情况（kind `car-monit`）

### 1.1 Kafka：4.4.0 KRaft 三节点高可用

| 项 | 配置 / 实测 |
|---|---|
| 清单 | `runtime-logs/wsl-kind-cilium/k8s/22a-kafka-ha.yaml` |
| 形态 | StatefulSet `kafka-ha` 3 副本，每节点 combined `broker,controller`，PVC 3Gi/节点 |
| 关键参数 | `CLUSTER_ID=MkU3OEVBNTcwNTJENDM2Qk`；`default.replication.factor=3`、`min.insync.replicas=2`、`offsets/transaction log RF=3/minISR=2`、`unclean.leader.election=false`；`-Xms256m -Xmx384m` |
| 单机 / HA 切换 | `144-kafka-mode.sh ha|single`：HA=StatefulSet `kafka-ha`，单机=Deployment `car-monit-kafka`（`22-kafka.yaml`），统一切换 Service `car-monit-kafka` 选择器 |
| 当前状态 | 3/3 Pod Running；quorum `LeaderId=3`、`CurrentVoters` 3 个（kafka-ha-0/1/2:9093）、`MaxFollowerLag=0`；`device-raw-data` 4 分区 RF3 全部 ISR=3 |
| 已验收 | `145-kafka-ha-verify.sh`：RF3 topic 生产/消费 20 条；强杀 controller leader 后 ISR 降为 2 仍可读写 21 条，Pod 回归后 ISR=3；单机模式切换与回切通过 |

### 1.2 Elasticsearch：9.5.7 三节点集群

| 项 | 配置 / 实测 |
|---|---|
| 清单 | `runtime-logs/wsl-kind-cilium/k8s/23a-es-ha.yaml` |
| 形态 | StatefulSet `es-ha` 3 副本全 `master,data`，PVC 4Gi/节点，共享 headless Service 9300/9200 |
| 关键参数 | `cluster.name=car-monit-es-ha`、`discovery.seed_hosts=es-ha-0/1/2...:9300`、`ES_JAVA_OPTS=-Xms384m -Xmx384m`、`xpack.security.enabled=false`、`xpack.ml.enabled=false` |
| 单机 / HA 切换 | `147-es-mode.sh ha|single`：HA=StatefulSet `es-ha`，单机=Deployment `car-monit-es`（`23-es.yaml`），统一切换 Service `car-monit-es` 选择器 |
| 当前状态 | 3/3 Pod Running；`_cluster/health`：`green`、3 节点、总活动分片 10（主分片 5）、主节点 `es-ha-1` |
| 已验收 | `148-es-ha-verify.sh`：2 分片 1 副本索引跨节点写读；强杀节点后仍可读写、节点回归 `green`；单机模式切换/回切通过 |

### 1.3 Flink：2.2.1 真集群 + Kubernetes HA

| 项 | 配置 / 实测 |
|---|---|
| 清单 | `runtime-logs/wsl-kind-cilium/k8s/40a-flink-ha.yaml` |
| 形态 | Session 集群：`flink-jobmanager` 2 副本（主备）+ `flink-taskmanager` 1 副本（4 slots）；同节点挂载共享 PVC 5Gi |
| HA 机制 | `high-availability.type: kubernetes`，leader 信息写入 ConfigMap `car-monit-flink-cluster-config-map`（`org.apache.flink.k8s.leader.restserver/dispatcher/resource_manager/job-*`）；checkpoint `file:///flink/data/checkpoints` |
| 作业 | 薄作业 jar `flink-trail-job-thin.jar` 提交 `TrailPipelineJob`，JobID `bfc9ac7b3695bf52b0476d078376169f`，当前 `RUNNING`（total 8，running 7 + `dictionary-bootstrap` finished 1） |
| 当前状态 | leader JM `flink-jobmanager-7cdbbdf49c-6f5pm`（IP 10.42.2.79），备机 `...-gv2px`，TM `...-xz6zg`；checkpoint 持续完成 |
| 已验收 | `159-flink-ha-failover-test.sh`：强杀 leader JM 后 ~8~22s 备机接管并从最新 completed checkpoint 恢复（日志 `Restoring job ... from Checkpoint N ... chk-N`）；强杀 TM 后 ~21s 重建并恢复 8/8；`161~169` 端到端注入验证：Kafka→解析→字典→raw ODS 落库、Flink 轨迹聚合→`zdata_trail_fitting` + `search_sync_outbox`、Redis Cluster TLS `trail:live:*` 写入（测试数据已清理） |

### 1.4 配套支撑组件（同集群）

- Redis：6 节点 Cluster（3 主 3 从）+ TLS（`redis-cluster-0..5`，客户端 JKS truststore），应用/Flask 共用（`154/168` 已验收）。
- PostgreSQL：CNPG `car-monit-pg-ha` 2 实例（`car-monit-pg-ha-1/2`，服务 `car-monit-pg-ha-rw:5432`）。
- 业务链路：api/backend/front/flink-cdc/search-sync 在测试期间曾临时缩到 0 副本腾挪内存，结束后已按原副本 1/1 恢复，当前全部 Running。

## 2. WSL Docker / Docker Compose 单机与集群部署能力

### 2.1 保留并修正原有 WSL 单机编排（docker compose）

- 原有 `/srv/compose/wsl-services/docker-compose.yml` 已可用；本轮修正容器名与实际运行容器不一致的问题：
  - `kafka` 服务 `container_name: kafka4.0` → `kafka4.4`
  - `elasticsearch` 服务 `container_name: es7` → `es9`
  - 原未受 compose 管理、手工创建的 `es9` 容器（bind `/srv/es/data`）已替换为 compose 托管同名容器（数据目录不变）。
- 修改前备份：`/srv/compose/wsl-services/docker-compose.yml.bak.20270102`；仓库镜像：`runtime-logs/wsl-docker-ha/compose/wsl-services-docker-compose.yml`。
- 保留 `legacy` profile（MySQL 8.0 / openGauss 3.0）与 og7、cmt-pg18、redis-single、cmt-mosquitto 定义；`.env`（600）仍在 `/srv/compose/wsl-services/.env`。
- 当前状态：`kafka4.4`、`es9` 测试后已停止（保留容器与数据，可随时 `cd /srv/compose/wsl-services && docker compose up -d kafka elasticsearch` 重新拉起）。

### 2.2 新增 WSL Compose 集群配置（已部署到 `/srv/compose/wsl-ha`，同时入库）

| 配置文件（仓库 `runtime-logs/wsl-docker-ha/compose/` = WSL `/srv/compose/wsl-ha/`） | 说明 |
|---|---|
| `kafka-ha-compose.yml` | Kafka 4.4.0 3 节点 KRaft（host 网络 19092/19094/19096；controller 19093/19095/19097），RF3/minISR2，数据 `/srv/compose/wsl-ha/kafka-ha/node{1,2,3}` |
| `es-ha-compose.yml` | ES 9.5.7 3 节点 master+data（host 网络 HTTP 19200/19201/19202；transport 19300/19301/19302），256m 堆/节点，数据 `/srv/compose/wsl-ha/es-ha/node{1,2,3}` |
| `flink-single-compose.yml` + `flink-single-config.yaml` | Flink 2.2.1 单机 Session 集群：1 JM + 1 TM，REST `127.0.0.1:18081`，镜像 `car-monit/flink-tools:kind-ha` |
| `flink-ha-compose.yml` + `flink-ha-config.yaml` | Flink 2.2.1 高可用：3 ZooKeeper + 2 JobManager 主备 + 1 TM，REST 18081/18082，ZK leader latch `/flink/car-monit-flink-wsl/leader/latch`，共享 `/srv/compose/wsl-ha/flink-ha/data` |
| `smoke/SmokeJob.java` + `172-prepare-wsl-compose.sh` | 冒烟作业（NumberSequenceSource + 限速 + DiscardingSink）与配置同步/编译脚本，产物 `/srv/compose/wsl-ha/flink-jars/smoke.jar` |

> 内存说明：WSL 内 kind 集群常驻占用约 9~10GB；测试前用 `171-kind-apps-scale.sh down` 临时将 kind 业务 Deployment（api/backend/front/flink-cdc/search-sync）缩到 0，测试完成后 `restore` 恢复，主集群 Kafka/ES/Flink HA 全程保持运行。

### 2.3 实机验收结果（2027-01-02，全部实跑通过）

| # | 组件 / 形态 | 部署方式 | 验收内容 | 结果摘要 |
|---|---|---|---|---|
| 1 | Kafka 单机 4.4.0 | 原 WSL compose（`/srv/compose/wsl-services` kafka） | 启动→quorum→建 topic→生产/消费 5 条 | `broker_ready_after=2s`；`ClusterId=5L6g3nShT-eMCtK--X86sw`，`CurrentVoters` 1 个（`127.0.0.1:9093`）；`consumed_messages=5`；`KAFKA_SINGLE_OK` |
| 2 | ES 单机 9.5.7 | 原 WSL compose（elasticsearch） | 启动→green→建索引→写入/读取/计数 | 32s 后 `health=green 1`，heap.max 352mb；`put_doc` created、`get_doc found=true`、`count=1`；`ES_SINGLE_OK` |
| 3 | Kafka HA 3 节点 KRaft | WSL compose `kafka-ha-compose.yml` | quorum/brokers→RF3 topic→20 条生产消费→强杀 controller leader→重启 | `quorum_ready_after=2s brokers=3 voters=3`；3 分区 ISR=3、20 条消费；stop leader(node3) 后 ISR 降为 2（分区 0/2 leader 切到 1，分区 1 leader 2），仍可写并消费 21 条；重启 4s 内 ISR 回到 3；`KAFKA_HA_OK` |
| 4 | ES HA 3 节点 | WSL compose `es-ha-compose.yml` | green 3 节点→2 分片 1 副本索引跨节点写读→杀节点→重启 | 40s 后 `green 3`（heap 256mb，master wsl-es-ha-1）；4 个分片 STARTED（每分片 p+r）；强杀 `wsl-es-ha-3` 后 `yellow 2`，读成功、写入 `successful=2 failed=0`；重启后 18s `green 3`；`ES_HA_OK` |
| 5 | Flink 单机 2.2.1（1 JM+1 TM） | WSL compose `flink-single-compose.yml` | REST/TM slots→提交 SmokeJob→RUNNING→checkpoint 落盘 | 4s 就绪（`flink-version 2.2.1`，1 TM / 4 slots）；Job `2b8f530407c0081c7d27de0036507ee0` RUNNING；6s 完成 `chk-1`（宿主机 `/srv/compose/wsl-ha/flink-single/data/checkpoints/<jid>/chk-1`）；cancel 返回 202；`FLINK_SINGLE_OK` |
| 6 | Flink HA（3 ZK+2 JM+1 TM） | WSL compose `flink-ha-compose.yml` | 主备选主→提交作业/checkpoint→强杀 leader→备机接管恢复→原 leader 回归 | 6s 就绪，1 TM/4 slots；leader=jm2；Job `cfacfa926ce8923869c7ad1e552a3d9c` RUNNING 并产生 `chk-1/chk-2`；`docker stop wsl-flink-jm2` 后 3s 由 jm1 接管，日志 `Restoring job ... from Checkpoint 2 ... chk-2`；重启 jm2 后回归备机，ZK `connection_info` 仍为 `http://jobmanager1:8081`、作业 RUNNING；`FLINK_HA_OK` |

### 2.4 实机过程中发现并修正的问题

1. **Kafka HA 容器 OOM 重启**：首版 `KAFKA_HEAP_OPTS=-Xms96m -Xmx160m`，KRaft 在 `BatchMemoryPool.tryAllocate` 报 `OutOfMemoryError: Java heap space`；改为 `-Xms192m -Xmx384m`（与 kind 一致）后稳定。
2. **Flink 2.x checkpoint 配置键变更**：`state.checkpoints.directory` 不被识别，提交作业报 `The configuration does not specify the checkpoint directory 'execution.checkpointing.dir'`；改为 `execution.checkpointing.storage: filesystem`、`execution.checkpointing.dir`、`execution.checkpointing.savepoint-dir`。
3. **Compose 容器名漂移**：`/srv/compose/wsl-services/docker-compose.yml` 写的是 `kafka4.0`/`es7`，实际运行容器为 `kafka4.4`/`es9`，导致脚本按名取不到容器；已对齐 compose 定义并重命名/重建托管容器。
4. **单机 ES 的遗留容器**：原 `es9` 为手工创建，无 compose 标签；本轮删除旧容器并由 compose 以同名重建（bind 数据 `/srv/es/data` 保留），使单机 ES 可由 compose 管理。
5. **Redis Cluster SCAN**：`redis-cli --scan` 仅扫描当前分片节点，跨分片需逐节点扫描（测试脚本 `168` 已处理）。

### 2.5 复跑与日常使用

```bash
# 1) 同步配置 + 重新编译冒烟作业
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/172-prepare-wsl-compose.sh

# 2) 原 WSL 单机服务（compose 托管）
cd /srv/compose/wsl-services
docker compose up -d kafka elasticsearch     # 单机 Kafka(9092) / ES(9200)
docker compose stop kafka elasticsearch

# 3) 集群模式（测试脚本会自动 up/down 并清临时数据；也可手工起停）
docker compose -p wsl-kafka-ha -f /srv/compose/wsl-ha/kafka-ha-compose.yml up -d
docker compose -p wsl-es-ha    -f /srv/compose/wsl-ha/es-ha-compose.yml up -d
docker compose -p wsl-flink-single -f /srv/compose/wsl-ha/flink-single-compose.yml up -d
docker compose -p wsl-flink-ha -f /srv/compose/wsl-ha/flink-ha-compose.yml up -d

# 4) 逐项验收 / 收尾检查
bash .../wsl-docker-ha/173-kafka-single-test.sh
bash .../wsl-docker-ha/174-es-single-test.sh
bash .../wsl-docker-ha/175-kafka-ha-test.sh
bash .../wsl-docker-ha/176-es-ha-test.sh
bash .../wsl-docker-ha/177-flink-single-test.sh
bash .../wsl-docker-ha/178-flink-ha-test.sh
bash .../wsl-docker-ha/180-verify-final-state.sh
```

> 注意：WSL 只有 12GB 内存，运行 WSL Docker 集群测试前先执行 `171-kind-apps-scale.sh down` 临时缩容 kind 业务 Deployment，测试后 `restore`；Flink HA 的 ZK/JM/TM 镜像与测试版 `car-monit/flink-tools:kind-ha` 已在本机；
> 所有测试数据（Kafka 测试 topic、ES 测试索引、Flink checkpoint）均在脚本收尾时删除，测试证据日志保存在宿主机 `D:\work\runtime-logs\wsl-docker-ha\*.log`。

## 3. 原有结论（Flink/Kafka/ES 生产集群 + WSL Docker/Compose）

- 生产形态的 Kafka（3 节点 KRaft）、ES（3 节点集群）、Flink（2 JM + 1 TM + K8s HA）已在 kind 集群落地并完成故障切换与端到端数据流验收，当前全部健康。
- 原有 WSL Docker / docker compose 单机部署能力已保留并修复（容器名对齐、compose 托管），并新增 Kafka/ES/Flink 的 WSL Compose 集群部署模板，全部在 WSL 实机通过功能与故障切换测试；测试后主集群业务副本已恢复、WSL 单机容器保持可启动的停止态。

## 4. Redis / PostgreSQL Docker Compose 单机与高可用（2027-01-02 新增）

### 4.1 Redis

| 形态 | 部署配置 | 实机验收（脚本 182/183） |
|---|---|---|
| 单机 | 原 `/srv/compose/wsl-services/docker-compose.yml` 的 `redis` 服务（`redis-single`，6379，镜像 redis:8.2，AOF） | 1s 后 `PING=PONG`；`SET/GET cm:wsl:single=hello-single`；`rdb_last_bgsave_status:ok`；停止后容器与数据保留，`docker compose up -d redis` 可随时再起 |
| 高可用 | 新 `compose/redis-ha-compose.yml`：6 节点 Redis Cluster（3 主 3 从），host 网络 7000-7005（cluster bus 17000-17005），配置模板 `compose/redis-ha/redis.conf.tpl` 由 172 生成 | `cluster_state:ok`、`cluster_size:3`、16384 slots 覆盖；跨 slot 写入 alpha/beta/gamma/delta 均可读；kill 主节点 7002 后 8s 内副本晋升（`masters=3`，`existing_get=val-alpha` 未丢），新写入成功；重启 7002 后 `cluster_known_nodes=6`、状态 ok；结束后 down 并清数据目录 |

### 4.2 PostgreSQL

| 形态 | 部署配置 | 实机验收（脚本 184/185） |
|---|---|---|
| 单机 | 原 `/srv/compose/wsl-services/docker-compose.yml` 的 `pg18` 服务（`cmt-pg18`，5433，PG 18.7 + Citus 14.2，数据 `/srv/pg18/data`） | 1s 就绪；`PostgreSQL 18.7 (Debian 18.7-1.pgdg13+5)`、`citus:14.2-1 / citus_columnar:14.2-1`；库 `opt2_design,postgres,traffic`；临时表 INSERT/SELECT/DROP 通过；同时清理了历史重复容器 `cmt-pg18-citus-old`，使 compose 名与 `cmt-pg18` 一致 |
| 高可用 | 新 `compose/pg-ha-compose.yml` + `compose/pg-ha/Dockerfile`（`car-monit/patroni-pg18:1.0`：postgres:18.7 + Patroni + python-etcd）+ `patroni.yml.tpl`（172 生成 3 份配置）；3 节点 etcd v3.5.15（`--enable-v2=true`）做 DCS，3 节点 Patroni 流复制（ttl 15s/loop_wait 5s/use_pg_rewind/use_slots），宿主端口 15441-15443（PG）、18011-18013（REST） | 3 节点 Patroni 集群选主成功（初始 leader=pg2）；写入表 `ha_test` 后 `pg_stat_replication` 显示 2 个 streaming 副本且 3 节点均可查到 row=1；`docker kill` 强杀 leader pg2 后 21s 自动切主到 pg3，无数据丢失（pg1/pg3 rows=2 both values）；重启 pg2 后以 replica 回归（`/replica` HTTP 200、`pg_is_in_recovery()=t`、rows=2）；`down -v` 清理通过 |

## 5. Flink CDC（OutboxRelay）单机与高可用（Compose + kind）

| 形态 | 部署配置 | 实机验收（脚本 189/190） |
|---|---|---|
| Compose 单机 | `compose/cdc-single-compose.yml`：`car-monit/flink-cdc:kind` 1 实例，host 网络直连 WSL Kafka(9092)/PG18(5433)，`--mode=outbox --batch=50` | 启动 1s 识别就绪；插入 5 条 `search_sync_outbox`（table=zdata_trail_fitting, op=I, status=0）后 1s 内全部 status=1 SENT；`search-sync-v2-trail` 偏移 +5；测试行清理 |
| Compose 高可用 | `compose/cdc-ha-compose.yml`：2 实例（`wsl-cdc-ha-1/2`）并发轮询 outbox（`FOR UPDATE SKIP LOCKED`） | 2 实例均就绪；首批 5 条由 cdc1 发送；`docker stop wsl-cdc-ha-1` 后第二批 5 条由 cdc2 发送（`cdc2 send=1`）；重启 cdc1 恢复 2/2；总 Kafka 偏移 +15（3 批共 15 条），无丢无重；测试行清理 |
| kind 单机 | 原 `k8s/41-flink-cdc.yaml`（Deployment replicas=1，镜像 `car-monit/flink-cdc:kind`） | rollout 成功、1/1 Running；插入 5 条 outbox 4s 内 SENT；Kafka 偏移 +5 |
| kind 高可用 | 新 `k8s/41a-flink-cdc-ha.yaml`：同镜像 Deployment replicas=2（RollingUpdate maxUnavailable 1）+ podAntiAffinity + `PodDisruptionBudget minAvailable=1` | 2/2 Running（分别落在 cilium-lab-worker 与 cilium-lab-worker2），PDB healthy 2/1；首批 5 条 SENT；`kubectl delete pod --force` 强杀一个 Pod，剩余副本 1s 内处理第二批 5 条，Replacement Pod 自动恢复 2/2；总 Kafka 偏移 +15；最终保持 HA（replicas=2 ready=2） |

## 6. Lakehouse 单机与高可用（Compose + kind）

- 镜像：`car-monit-lakehouse:1.0.0`（脚本 181g，`docker build --network host`），kind 版本 `car-monit-lakehouse:kind`（`194`：烘焙 registry.json/contracts/examples 到 `/etc/lakehouse`，并 `kind load` 到 cilium-lab，同时加载 `tabulario/iceberg-rest:1.6.0`）。
- 对象存储取舍：本机镜像源无法拉取 MinIO；SeaweedFS 3.80 S3 网关在接收 Java S3FileIO 的 aws-chunked 上传时把分块头写入对象（manifest 以 `1CB\r\nObj` 开头），导致 pyiceberg avro 解析 `SystemError: Negative size`。改用 Iceberg REST 的本地文件系统 warehouse（HadoopFileIO）：
  - Compose：宿主共享目录 `/srv/compose/wsl-ha/lakehouse/warehouse` 挂载到 iceberg-rest/ingest/api 的 `/warehouse`；`LAKEHOUSE_WAREHOUSE=file:///warehouse/`，`LAKEHOUSE_CATALOG_PROPERTIES={}`；
  - kind：PVC `lakehouse-warehouse`（RWO local-path）+ 所有 lakehouse Pod 固定 `nodeSelector: kubernetes.io/hostname=cilium-lab-worker`，以同一节点挂载共享目录；生产多节点可替换为 S3/MinIO + RWX。
- 契约/注册表：Compose 挂载 `/srv/compose/wsl-ha/lakehouse/{registry.json,contracts,examples}`，kind 镜像内置；API/ingest 以 `runAsUser 0` 运行以写共享目录。

| 形态 | 部署配置 | 实机验收（脚本 186/187/192） |
|---|---|---|
| Compose 单机 | `compose/lakehouse-single-compose.yml`：Kafka 4.4.0（19092）+ PG18 Catalog + Iceberg REST 1.6.0（18181，本地 warehouse 共享目录）+ ingest/api 单副本 API 18088 | Iceberg REST healthy；`bootstrap` 建表 `bronze.bronze_raw_event`；`sample --per-source 1` 生成 12 条样本→转为 value 写入 `traffic.raw.v1`（6 分区 RF1）；`/v1/status`：`committedOffsets=12`、`latestBatch.rows=12`、`snapshots=1`、`tableSnapshots=1`；`/readyz` catalog ok/table ready；`/metrics` 91 行；down -v 清理 |
| Compose 高可用 | `compose/lakehouse-ha-compose.yml`：Iceberg REST x2 + ingest x2 + api x2 + Nginx（`nginx-lb.conf`：resolver 127.0.0.11 + upstream `resolve` 动态解析，18088->api、18181->catalog），共享 Kafka/PG/warehouse | 全部 6 个应用容器 + infra 启动；首批 12 条 → `committedOffsets=12`、`snapshots=1`；`docker stop api1` 后经 Nginx `/healthz` 与 `/v1/status` 仍 200（api2 服务）；`docker stop ingest1` 后第二批 12 条由 ingest2 处理（2 次 Bronze 提交），`snapshots=2`、pyiceberg `scan().to_arrow().num_rows=24`，Kafka 实际偏移合计 24；重启 api1/ingest1 恢复，`/readyz=ready`；down -v 清理 |
| kind 单机 | `k8s/50-lakehouse-common.yaml` + `50-lakehouse-single.yaml`：ns lakehouse、ConfigMap、Secret、PVC、Services、iceberg-rest/ingest/api 各 1 副本（initContainer 分别做 bootstrap / wait-table） | 3 Deployment 1/1 Running；topic `traffic.raw.v1` RF3 6 分区；12 条事件 → `committedOffsets=12`、`latestBatch.rows=12`、pyiceberg 扫描 12 行 |
| kind 高可用 | 新 `k8s/50-lakehouse-ha.yaml`：三类 Deployment 各 2 副本 + 3 个 PDB（minAvailable 1），其余同 single | 6 Pod 2/2 Running（全部在 cilium-lab-worker，复用 RWO PVC），3 个 PDB desired=1；第二批 12 条 → 表 24 行；强杀一个 ingest Pod 期间第三批 12 条仍落库（最终 36 行）并自动恢复 2/2；强杀一个 api Pod 后 Service `/healthz` 仍 200（由另一 api 服务），7s 恢复 2/2；最终 `snapshots=4`、pyiceberg 扫描 36 行；`LAKEHOUSE_KIND_OK` |

排障要点：
- Flink 2.x checkpoint 配置键为 `execution.checkpointing.{storage,dir,savepoint-dir}`；
- Patroni 镜像用 python-etcd（v2 API）时需要 etcd 开启 `--enable-v2=true`，且 PG18 容器数据卷应挂在 `/var/lib/postgresql`（named volume 继承 postgres 属主）；
- K8s Service 名 `lakehouse-api` 会向 Pod 注入同名环境变量 `LAKEHOUSE_API_PORT=tcp://...`，与 Lakehouse `LAKEHOUSE_API_PORT` 冲突 → Pod spec `enableServiceLinks: false`；
- 失效 APIService `v1beta1.external.metrics.k8s.io`（KEDA 残留）会阻塞 namespace 删除（DiscoveryFailed），已删除；
- Lakehouse `sample` 输出为 `{topic,partition,offset,value}` 包装格式，发 Kafka 时需取 `.value`；批量事件需使用 `--per-source N` 的 `-0/-1/...` 后缀保持 eventId 唯一且 payloadHash 有效。

## 7. 收尾状态与复跑命令

- kind：`car-monit` 命名空间核心组件全部健康（Kafka HA 3 节点 quorum 3 voters、ES green 3、Flink HA 作业 RUNNING 7 running+1 finished、PG HA 2/2、Redis Cluster 6 节点、业务 api/backend/front/search-sync 1/1）；CDC 为 HA 2/2 + PDB；`lakehouse` 命名空间 6 个应用 Pod（各 2/2）+ PDB + PVC Bound，API `/v1/status` 正常。
- WSL Docker：单机 `kafka4.4`/`cmt-pg18` 恢复为停止基线；`/srv/compose/wsl-services/docker-compose.yml` 与 `/srv/compose/wsl-ha/*.yml` 全部 `docker compose config` 校验通过；无残留测试容器；内存 available 约 1.5GB（含 swap 可用）。

```bash
# Redis / PG
bash .../wsl-docker-ha/182-redis-single-test.sh
bash .../wsl-docker-ha/183-redis-ha-test.sh
bash .../wsl-docker-ha/184-pg-single-test.sh
bash .../wsl-docker-ha/181e-build-pg-ha-image.sh   # 首次构建 Patroni 镜像
bash .../wsl-docker-ha/185-pg-ha-test.sh
# CDC
bash .../wsl-docker-ha/189-cdc-compose-test.sh
bash .../wsl-docker-ha/190-kind-cdc-test.sh
# Lakehouse
bash .../wsl-docker-ha/181g-build-lakehouse-image.sh
bash .../wsl-docker-ha/194-build-and-load-kind-lakehouse-image.sh
bash .../wsl-docker-ha/186-lakehouse-single-test.sh
bash .../wsl-docker-ha/187-lakehouse-ha-test.sh
bash .../wsl-docker-ha/192-kind-lakehouse-test.sh
# 收尾复核
bash .../wsl-docker-ha/193-final-verify-state.sh
```

> 说明：上述脚本按 171-kind-apps-scale.sh down → 测试 → restore 的顺序使用（192 等 kind 测试与 WSL compose 测试共用 12GB 内存）；测试脚本自带 down/清数据逻辑，测试证据日志保存在 `D:\work\runtime-logs\wsl-docker-ha\*.log`。

## 8. 镜像治理落地（2027-01-01，脚本 201-212，详见 wsl-image-mgmt/IMAGE-MANAGEMENT.md）

- 本地 registry `car-monit-registry:5000` 接入 kind 网络；`certs.d` 为 8 个镜像源配置本地 registry 优先 mirror；kubelet 按需拉取实测通过（控制面节点无 alpine 镜像时 510ms 从本地 registry 拉取成功）。
- 集群 46 个工作负载镜像推送本地 registry（47 repos / 4.7GB）；3 个 digest 引用 cilium 镜像保留节点本地（cilium/cilium-envoy DaemonSet 全节点，operator 当前节点）。
- 节点最小集：control-plane 15→1.5GB（37→10 镜像）、worker 17→11GB（47→14）、worker2 19→4.7GB（50→17）。
- 宿主 Docker：63→23 镜像（含 tag 别名）、17.85→7.78GB；保留 WSL Compose 引用镜像 + `python:3.12-slim` + 运行中容器镜像。
- CNCF 缩容栈镜像（grafana/loki/keda/argocd/kyverno/dex/prometheus/otel 等）宿主与三节点 0 份，仅本地 registry 1 份。
- 事件：清理过程 WSL 无响应一次并重启；Redis Cluster 出现 CLUSTERDOWN，用 `136-repair-cluster-meet.sh` 修复后将 backend 重启恢复；最终全集群无异常 Pod、Kafka quorum 3、ES green 3、Flink 作业 RUNNING（checkpoint 165/166 正常）、Lakehouse healthz=200/snapshots=4、CDC HA 2/2、backend 1/1。

## 9. 2027-01-01 追加：metrics-server、RustFS S3 与 S3 客户端抽象、遗留项收口

> 说明：本节变更取代第 6 节中 Lakehouse 本地文件 warehouse（`file:///warehouse/` + RWO PVC/固定 worker 节点）方案；旧方案保留为历史记录。

### 9.1 kind metrics-server（kubectl top）

- 现象：`kubectl -n car-monit top pods` 报 `error: Metrics API not available`（集群此前未部署 metrics-server）。
- 镜像源：`registry.k8s.io` 重定向到 us-west2-docker.pkg.dev 超时；Docker Hub 经 docker.1ms.run 拉取时 blob 重定向到 cloudfront-docker-cf.mrs.1ms.run 超时。验证 `codeload.github.com`、`api.github.com`、`goproxy.cn` 可达，采用 **Go 源码编译 metrics-server v0.7.2 静态二进制 + alpine:3.20** 构建 `car-monit/metrics-server:0.7.2`。
- 清单：`wsl-kind-cilium/k8s/00-metrics-server.yaml`（ServiceAccount/ClusterRole/RoleBinding/ClusterRoleBinding/Service/APIService `v1beta1.metrics.k8s.io`/Deployment；`--kubelet-insecure-tls` 适配 kind 自签 kubelet 证书；`runAsUser 1000`、readOnlyRootFilesystem、`/tmp` emptyDir；requests 20m/64Mi、limits 200m/128Mi）。
- 脚本：`wsl-docker-ha/213-install-metrics-server.sh`（缺镜像时自动下载源码+Go 编译+构建镜像，再 kind load、apply、等待 APIService Available 并用 `kubectl top` 验证）。
- 验收：`apiservice_available=True`、`deploy_ready=1`；`kubectl top nodes` 与 `kubectl -n car-monit top pods` 正常输出（例如 backend 466Mi/apiserver 指标正常）。

### 9.2 RustFS S3 对象存储与 Lakehouse S3 化（T3/T4）

- 镜像：`rustfs/rustfs:latest`（GHCR 镜像站 `ghcr.nju.edu.cn/rustfs/rustfs:latest` 可达，811MB，digest `sha256:2b7ab5b97481d4670de29826b09999ec809ad94e1825cec39642023477742620`），脚本 `214-prepare-rustfs-image.sh` 负责拉取/tag/仅加载 worker 与 worker2（控制面带 NoSchedule 污点，不重复占用 800MB）。
- kind 资源并入 `k8s/50-lakehouse-common.yaml`：Secret `lakehouse-s3`（dev 凭据）、PVC `rustfs-data`（5Gi standard）、Deployment `rustfs`（initContainer 以 root 修正 local-path 卷属主为 10001，再以 uid 10001 运行；readiness/liveness `/health`；requests 50m/128Mi、limits 500m/256Mi；Recreate 策略）、Service `rustfs:9000/9001`。
- 配置变更：
  - ConfigMap `lakehouse-env`：`LAKEHOUSE_WAREHOUSE=s3://lakehouse/warehouse`、`LAKEHOUSE_S3_CLIENT=boto3`、`LAKEHOUSE_S3_ENDPOINT=http://rustfs:9000`、`LAKEHOUSE_S3_REGION/PATH_STYLE` 与 `LAKEHOUSE_MEDIA_ENDPOINT/BUCKET/REGION`；
  - 移除 `lakehouse-warehouse` PVC、各 Deployment 的 `nodeSelector: cilium-lab-worker` 与 `/warehouse` 挂载 → lakehouse Pod 可跨节点调度；
  - `lakehouse-iceberg-rest` 使用 `CATALOG_WAREHOUSE=s3://lakehouse/warehouse` + `CATALOG_IO__IMPL=org.apache.iceberg.aws.s3.S3FileIO` + `CATALOG_S3_ENDPOINT/PATH__STYLE__ACCESS` + `AWS_ACCESS_KEY_ID/SECRET_ACCESS_KEY`（来自 Secret）；
  - `lakehouse-ingest` bootstrap initContainer 与 api 容器注入 S3/媒体凭据；`bootstrap` 自动 ensure warehouse+media bucket，新增 CLI 子命令 `lakehouse s3-init`；
  - `lakehouse-api` Service 改 `NodePort 30081`（30080 已被 `monitoring/kps-grafana` 占用）。
- 验收（192，kind）：
  - namespace 重建 + common/single apply；RustFS 8-10s Ready；bootstrap 日志 `已确保 S3 bucket 存在 buckets=[warehouse:lakehouse, media:car-monit-media]`；RustFS `/data` 出现 `lakehouse`、`car-monit-media`；
  - 单机 12 条样本 → `committedOffsets=12`、扫描 12 行；HA 各 2 副本+3 PDB → 24 行；强杀 ingest/api Pod 后恢复 2/2，全流程 `LAKEHOUSE_KIND_OK`；最终 `offsets=36`、表 41 行、warehouse 文件 113 个（41 行=36 去重事件+5 条强杀窗口重放重复，见 T16）；
  - NodePort 30081 在 worker/worker2 节点 IP 上 `/healthz` 200；`/v1/status`（带令牌）200、无令牌 401；`/v1/schema`、`/v1/offsets`、`/v1/maintenance/plan` 200；`/api/v1/lake/captures` 返回 503（lh_silver 未物化，语义化错误）、`/media/*` 返回 503（未配置 LAKEHOUSE_CTL_DSN），非 404/500。
- 验收（186/187，WSL Compose，模板含 `rustfs` 服务，数据目录 `/srv/compose/wsl-ha/rustfs/{data,ha-data}` 由 172 准备并 chown 10001）：
  - 单机：`s3-init` 输出 warehouse+media 桶；bootstrap 建表；12 条 → `committedOffsets=12`、12 行、RustFS 43 文件；`LAKEHOUSE_SINGLE_OK`；
  - HA：RustFS + 2 iceberg-rest + 2 ingest + 2 api + nginx；杀 api1 后 Nginx 仍可访问；杀 ingest1 后 ingest2 续传；最终 `committedOffsets=24`、表 24 行、snapshots=3、RustFS 113 文件；`LAKEHOUSE_HA_OK`。

### 9.3 S3 客户端抽象（`car-monit-api` 仓库 `car-monit-lakehouse`）

- 新增 `src/lakehouse/storage/s3.py` + `__init__.py`：
  - `S3Client` 协议（`ensure_bucket`、`put_object(if_none_match)`、`head_object`、`get_object`、`delete_object`、`list_objects`、`presign_get`），统一未命中=None、条件写入冲突=False、metadata 键小写、分页 token；
  - `S3Settings`（endpoint/bucket/access_key/secret_key/region/path_style/client/timeout/retries）→ `catalog_properties()` 生成 PyIceberg `s3.*` 属性，`validate()` 校验；
  - `register_s3_client` / `create_s3_client` 工厂注册表：内置 `boto3`（默认，`[s3]` extra）与 `minio`（可选，`[s3-minio]` extra，未安装时仅选中才报 ImportError）；后续新增 SDK/存储只需实现协议并注册，业务代码不改；
  - `extract_bucket_from_uri` 解析 `s3://` bucket。
- 改造：
  - `media/store_s3.py`：`S3MediaStore` 改为通过 `S3Client` 接口操作（支持 `client=` 注入或 `client_name=` 工厂创建），保留原有 10 个 S3 语义测试全部通过；
  - `config.py`：新增 `s3: S3Settings`、`LAKEHOUSE_S3_*` 加载、`catalog_properties()` 与显式 `LAKEHOUSE_CATALOG_PROPERTIES` 覆盖规则、S3 warehouse 必填 endpoint/凭据校验、redacted 脱敏；
  - `catalog.py`：`build_catalog` 改用合并后的 S3 属性；
  - `cli.py`：`_media_ctx_kwargs` 支持 `LAKEHOUSE_MEDIA_CLIENT`/`LAKEHOUSE_S3_CLIENT` 切换；新增 `s3-init` 子命令；`bootstrap` 自动 ensure warehouse/media 桶；
  - `pyproject.toml`/`Dockerfile`：`[s3]` extra 与镜像安装 `.[kafka,postgres,s3]`（镜像内 boto3 1.45.11）；`README.md`/`.env.example` 同步 S3 配置与抽象说明；
  - T10 位点：`writer.py` 每批次按当前快照合并位点；`offsets.py` 的 `offsets_from_table`/`latest_batch` 改为按分区合并最近 50 个快照最大值（覆盖 PyIceberg 并发内部重试把旧属性写入新快照的场景）。
- 验证：
  - 单元测试（WSL `/srv/car-monit/venv-lakehouse`）：`pytest tests/` **724 passed, 10 skipped**（含新增 `tests/test_storage_s3.py` 11 例、writer/offsets 合并用例；10 skipped 为无 S3 端点时的 S3 语义测试）；
  - 针对真实 RustFS（`127.0.0.1:9000`）：`tests/test_media_store_s3.py` **10 passed**；
  - 本地 RustFS + venv 验证 SQL Catalog `s3://lakehouse/warehouse`：`s3-init` 建桶、`bootstrap` 在 RustFS 生成 `metadata/00000-*.metadata.json`、`catalog_properties` 生效；
  - `car-monit-lakehouse:1.0.0` 与 `:kind` 已重建并 load 到 3 节点，kind 192 / compose 186/187 使用最终镜像通过。

### 9.4 遗留项收口与运维脚本

- `wsl-image-mgmt/211-post-reboot-health.sh`：新增等待节点 Ready、检查 Redis Cluster 6 节点 `cluster_state` 非 ok 时自动执行 `136-repair-cluster-meet.sh`（T13）；并补充 metrics-server、Lakehouse/RustFS 检查。
- `193-final-verify-state.sh`：补充 metrics-server/`kubectl top`、RustFS 桶与对象数、Lakehouse S3 location/offsets、NodePort 30081 检查；修复 Flink leader Pod 匹配（`RESTARTS` 列带 `(47m ago)` 导致 `awk $6` 偏移，改为 JSONPath 按 `status.podIP` 匹配）。
- `172-prepare-wsl-compose.sh`：创建并 chown 10001 `/srv/compose/wsl-ha/rustfs/{data,ha-data}`。
- 本轮 WSL 因高负载/编译重启一次：节点恢复后 Redis Cluster `CLUSTERDOWN` 使 backend CrashLoop，执行 136 修复后恢复（已沉淀到 211 自动修复）。
- 最终收尾复核（`193`）：kind 全部 Pod 健康（API/backend 1/1、CDC 2/2、Lakehouse 2/2×3、RustFS 1/1、metrics API Available=True、Flink 作业 RUNNING 7+1 finished、Kafka quorum 3、ES green 3），WSL Compose 全部 config 校验通过，无残留测试容器，内存 available 约 1.8GB。
- 临时 WSL 日志（不入库）：`/srv/car-monit/logs/kind-lakehouse-s3-192.log`、`/srv/car-monit/logs/compose-lakehouse-s3-186.log`、`compose-lakehouse-s3-187-final.log`、`final-verify-193.log`、`build-lakehouse-image-181g.log`。

