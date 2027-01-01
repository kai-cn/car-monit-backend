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

## 3. 结论

- 生产形态的 Kafka（3 节点 KRaft）、ES（3 节点集群）、Flink（2 JM + 1 TM + K8s HA）已在 kind 集群落地并完成故障切换与端到端数据流验收，当前全部健康。
- 原有 WSL Docker / docker compose 单机部署能力已保留并修复（容器名对齐、compose 托管），并新增 Kafka/ES/Flink 的 WSL Compose 集群部署模板，全部在 WSL 实机通过功能与故障切换测试；测试后主集群业务副本已恢复、WSL 单机容器保持可启动的停止态。
