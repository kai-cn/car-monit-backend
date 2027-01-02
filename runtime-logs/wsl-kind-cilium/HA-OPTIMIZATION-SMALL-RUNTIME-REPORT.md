<!--
@description car-monit WSL Kind 小核心常驻形态落地报告：Redis/CNPG/Kafka/Flink/Lakehouse 副本收敛、Redis 与 CNPG 迁移 Longhorn、ResourceQuota、批次脚本扩展与终检证据
@author Tencent Hunyuan Hy
@date 2027-01-02 20:45:00
@usage 交接/验收查阅；配套脚本 181~186、179 扩展模式、70-cnpg.yaml/21c-redis-cluster.yaml 清单更新
@dependencies WSL openEuler-24.03-LTS-SP4、kind cilium-lab（K8s 1.32.2）、Longhorn 1.12.2、CNPG 1.31.0、177 变通层
-->

# car-monit WSL Kind 小核心常驻形态落地报告（2027-01-02）

## 1. 目标运行形态（用户指定）与终检结果

| 组件 | 目标副本 | 实际 | 存储 | 备注 |
| :--- | :--- | :--- | :--- | :--- |
| Redis Cluster | 6 | 6，`cluster_state=ok` ×6 | **longhorn**（data-redis-cluster-0..5 全量迁移，sts 模板同步改 longhorn） | Pod 分布 2/2/2 跨 3 节点（control-plane×2、worker×2、worker2×2） |
| CNPG | 1（shared_buffers 调小） | 1，`Cluster in healthy state`，`shared_buffers=128MB`，request/limit=256Mi/512Mi | **longhorn**（car-monit-pg-ha-1 8Gi） | 数据从最近 pg_dump 恢复（见 §3） |
| API / Backend / Front | 各 1 | 1/1 | - | Gateway 200 |
| Kafka | 1 | 1（KRaft 单 broker） | longhorn（data-kafka-ha-0；ha-1/2 卷保留） | |
| Flink JM / TM | 各 1 | 1/1 | local-path（共享 RWO PVC 未迁） | 跨节点打散仍依赖 RWX/S3（阶段 4） |
| Lakehouse api/iceberg-rest/ingest | 各 1 | 1/1 | - | |
| rustfs | 1 | 1 | longhorn | |
| ES / CDC / Search-sync | 0 | 0 | ES 数据卷 longhorn（迁移保留） | |

`186-verify-small-runtime.sh` **RESULT: PASS**；内存约 7.4Gi/12Gi（available 4.5Gi），节点内存 ~25%。

## 2. 未完成项推进

### 2.1 Redis Cluster → Longhorn（`182-migrate-redis-longhorn.sh`）
- 流程：临时缩 API/Backend + redis sts=0 → `178` 逐 PVC 迁移（diff 校验通过）→ sts `volumeClaimTemplates.storageClassName=longhorn`（JSON 重建）→ 扩回 6 → `136-repair-cluster-meet.sh` 修复 Pod IP → API/Backend 恢复。
- 结果：6/6 `cluster_state:ok`；Pod 跨 3 节点分布；API/Backend rollout 完成。

### 2.2 CNPG → Longhorn（重要教训）
- **不可行路径（已验证）**：直接缩容到 1 实例后暂停 operator、删除实例 Pod 并用 `178` 换 PVC。CNPG 会进入
  `Cluster is unrecoverable ... no PersistentVolumeClaims (PVCs) exist`，并持续
  `refusing to create the primary instance because the cluster already initialized`（operator 只认 controller ownerRef 的 PVC，且拒绝为已初始化集群凭空重建主实例；hibernation on/off 也无法恢复，参见上游 issue #9423）。
  已回滚：为 PVC 补 `cnpg.io/cluster/pvcRole/instanceName` 标签、`cnpg.io/pvcStatus=ready` 注解与 controller ownerRef 均无法解除该状态。
- **可行路径（已实施，`184-rebuild-cnpg-longhorn.sh`）**：
  1. 删除旧 Cluster（旧 local-path PV Retain 保留、失败迁移产生的 Longhorn 卷保留作备份）；
  2. 应用更新后的 `70-cnpg.yaml`（instances=1、`storage.storageClass: longhorn`、`shared_buffers: 128MB`、256Mi/512Mi，移除 `postgresql.synchronous`）；
  3. 新集群 healthy 后，从 `car-monit-pg-backup` PVC 中最新 dump（`traffic-20270102-023011.dump`，custom 格式）经 worker 节点流式
     `pg_restore --no-owner --no-privileges` 恢复到 `traffic` 库，并把 public 表属主改回 `app`；
  4. 重启 API/Backend 加载新的 `-app` secret，Gateway 三入口 200。
- 注意：恢复基准为 2027-01-02 02:30 的定时备份；之后未落盘的事务会丢失（当前无写入型业务运行，CDC/Search-sync=0）。
- **后续迁移建议**：CNPG 严禁直接换 PVC；应采用「重建 + `pg_restore` 恢复」或 CNPG 原生 `bootstrap.recovery`/VolumeSnapshot 流程。

### 2.3 ResourceQuota（`185-apply-resource-quota.sh`）
- `car-monit` 命名空间 ResourceQuota：`requests.memory=8Gi`、`limits.memory=12Gi`、`persistentvolumeclaims=40`。
- 当前用量：requests 2656Mi / limits 4416Mi / PVC 22，配额内。

### 2.4 批次脚本扩展（`179-car-monit-batch.sh`）
- 新增 `batch-small`（本报告的目标形态，含 CNPG 1 实例/128MB/Longhorn 参数）与 `restore-ha`（CNPG 3 实例 + 同步复制 + Kafka 3 + Flink 2/2 + Lakehouse 2）。
- `restore-ha` 注意：CNPG 从 1 实例扩到 3 会自动 pg_basebackup 新实例；shared_buffers/资源同步调回。

## 3. Longhorn 迁移覆盖现状

| PVC | StorageClass | 说明 |
| :--- | :--- | :--- |
| data-es-ha-0/1/2 | longhorn | ES 迁移（前轮） |
| data-kafka-ha-0/1/2 | longhorn | Kafka 迁移（前轮） |
| data-redis-cluster-0..5 | longhorn | 本轮迁移 |
| car-monit-pg-ha-1 | longhorn | 本轮重建恢复 |
| lakehouse/rustfs-data | longhorn | 前轮迁移 |
| flink-ha-data | standard | 共享 RWO，待 RWX/S3（阶段 4） |
| car-monit-pg-backup / redis-backup | standard | 备份卷（可后续迁移） |
| car-monit-es-data / car-monit-kafka-data / pg18-data / redis-data / redis-ha-* | standard | legacy 未使用，待确认清理 |

## 4. 脚本/清单索引（本轮新增）
- `181-scale-small-runtime.sh`（目标形态缩放 + CNPG 参数调整；单实例需删除 `postgresql.synchronous`，`number=0` 不被 schema 接受）
- `182-migrate-redis-longhorn.sh`、`183-migrate-cnpg-longhorn.sh`（CNPG 直接换 PVC 不可行的实证脚本，保留作教训）
- `184-rebuild-cnpg-longhorn.sh`（CNPG Longhorn 重建 + 数据恢复）
- `185-apply-resource-quota.sh`、`186-verify-small-runtime.sh`（终检）
- 清单：`70-cnpg.yaml`（1 实例/Longhorn/128MB/256Mi-512Mi）、`21c-redis-cluster.yaml`（volumeClaimTemplates longhorn + 32Mi/128Mi 资源）、`179` 扩展模式
