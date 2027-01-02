<!--
@description car-monit WSL Kind 高可用落地手册续作报告：Longhorn 1.12.2 部署与 WSL 内核 iSCSI 变通层、阶段 1 跨节点 PVC 验收、阶段 2 ES/Kafka/RustFS 迁移到 Longhorn、批次脚本、资源修正与验收证据
@author Tencent Hunyuan Hy
@date 2027-01-02 16:25:00
@usage 交接/验收查阅；配套脚本 175~180、wsl-iscsi-watcher.sh、longhorn-values.yaml、k8s 清单与 OPS-KIND-CARMONIT.md
@dependencies WSL openEuler-24.03-LTS-SP4、kind cilium-lab（K8s 1.32.2，3 节点）、Longhorn chart 1.12.2、Cilium 1.20.6、CNPG 1.31.0
-->

# car-monit WSL Kind 高可用手册续作报告（Longhorn 落地 + 阶段 1/2 推进）

落地时间：2027-01-02 16:25:00 (+08:00)，集群：`kind-cilium-lab`（1 control-plane + 2 worker，已移除 control-plane `NoSchedule` 污点使 3 节点均可调度）。

## 1. 本轮新增成果总览

| 项目 | 状态 | 关键证据 / 说明 |
| :--- | :--- | :--- |
| Longhorn 部署 | 完成 | chart **1.12.2**（K8s 1.32.2 兼容；1.13.x 要求 K8s >=1.34），namespace `longhorn-system`，3 个 `nodes.longhorn.io` Ready/Schedulable，3 个 `instance-manager` Running，StorageClass `longhorn` numberOfReplicas=1 |
| 阶段 1：跨节点 PVC | 完成 | `176-verify-longhorn-pvc.sh` PASS：worker 写入 → 删除 Pod → Longhorn 卷 detach/attach → worker2 读取校验和一致，replica=1 |
| WSL iSCSI 变通层 | 完成并开机自启 | `177-setup-wsl-iscsi-hybrid.sh` + `wsl-iscsi-watcher.sh`，systemd 单元 `car-monit-wsl-iscsi-hybrid.service` enabled |
| 阶段 2：ES 迁移 Longhorn | 完成 | `data-es-ha-0/1/2` 全量迁移到 longhorn，3 Pod 打散 3 节点，cluster green；删除 `es-ha-1` 重建后恢复 green |
| 阶段 2：Kafka 迁移 Longhorn | 完成 | `data-kafka-ha-0/1/2` 迁移到 longhorn，3 Pod 打散 3 节点；KRaft 3 voters，`traffic.raw.v1` ISR=1,2,3；删除 controller leader `kafka-ha-2` 后 quorum 切换、ISR 恢复 3；临时 topic 写入/消费/删除通过 |
| 阶段 2：Lakehouse RustFS 迁移 | 完成 | `rustfs-data` 迁移 longhorn；Lakehouse 6 Pod + rustfs 共 7 Pod 跨 3 节点，无固定单节点 |
| 阶段 2：批次按需启停 | 完成 | `179-car-monit-batch.sh`（已安装 `/usr/local/bin/car-monit-batch.sh`），支持 batch-es/batch-kafka/batch-flink/batch-data/restore-core/status；批次 D（CDC 2 + Search-sync 1 + Lakehouse）验收通过，CDC 位于 worker/control-plane 不同节点 |
| 资源修正（手册第二章） | 完成（CNPG 1 处例外） | 见第 4 节；CNPG 因 `shared_buffers=512MB` 校验要求无法用请求 256Mi，改用最小可行 512Mi/1024Mi |
| 阶段 2 Flink 打散（批次 C） | 受限未完成 | 共享 PVC `flink-ha-data` 为 RWO；Longhorn **RWX** 测试在 CSI NodeStage NFS 挂载阶段超时/卡住；需阶段 4 RustFS S3 方案后移除 `nodeSelector`，当前保留 JM2/TM2 同 worker 节点（PDB ALLOWED=1） |
| 其余 PVC 迁移 | 未迁移（记录残留） | Redis Cluster 6×2Gi、CNPG 3×8Gi、`flink-ha-data` 5Gi、备份/legacy PVC 仍为 standard(local-path)，见第 6 节 |
| 资源上限保护 | 未应用（记录原因） | 未建 ResourceQuota：全量对象同时开启 requests 仍超 8Gi，按需批次运行下暂不设硬配额，见第 6 节 |

## 2. WSL2 + Kind 下 Longhorn V1(iSCSI) 的四个内核/容器限制与变通实现（关键）

WSL 内核（6.18.58.1）+ Kind 节点容器环境无法直接按标准 Longhorn V1 运行，本轮定位并自动化了如下变通层（Longhorn 控制面/数据面镜像与逻辑保持不变）：

1. **iSCSI netlink 不支持非 init netns（根因）**
   - 现象：节点内 systemd `iscsid` 在 Longhorn iSCSI login 时崩溃 `iscsid: sendmsg: bug? ctrl_fd 5`；Longhorn 报 `Failed to start up frontend: ... can not connect to iSCSI daemon (111)`。
   - 参考：minikube #19400、open-iscsi #214：WSL/LXC 环境下 iSCSI netlink 仅 init netns 可用。
   - 变通：仅在 **WSL 宿主 init netns** 运行一个真实 `iscsid`；它通过 `nsenter --target <node PID> --pid --mount --root /usr/sbin/iscsid` 创建（进入 primary 节点 PID+mount ns 写入 `/run/iscsid.pid`，但**不切 --net**）。其余 kind 节点的 `/run/iscsid.pid` 指向本节点 PID 命名空间内、进程名 `iscsid` 的占位进程（`/usr/local/bin/iscsid`，从 `/bin/sleep` 复制；因 `/run`、`/tmp` 为 noexec，必须放 `/usr/local/bin`）。Longhorn 源码 `NewNamespaceExecutor` 按进程 `Name=iscsid` 扫描 `/host/proc`，随后 `nsenter --mount=/host/proc/<pid>/ns/mnt --net=/host/proc/<pid>/ns/net` 即进入节点 mount ns + 宿主 netns，isdciadm 连接宿主抽象 socket `@ISCSIADM_ABSTRACT_NAMESPACE`，netlink 在 init netns 成功。
   - 宿主路由：WSL 宿主通过 docker netns=host 的 `alpine:3.20 ip route replace <podCIDR> via <nodeIP>` 添加 3 个 PodCIDR 路由（由 K8s API 的 `node.spec.podCIDR` + `InternalIP` 动态生成），使宿主 netns 的 iSCSI initiator 能连通各节点 instance-manager Pod 的 3260 端口。
2. **iSCSI 登录后不自动扫描 SCSI LUN**
   - 现象：`iscsiadm --login` 成功（session LOGGED_IN、host1 建立）但无 `/dev/sdX`，Longhorn 报 `cannot find iSCSI device`；手工 `echo "- - -" > /sys/class/scsi_host/host1/scan` 立即产生 `/dev/sde`。
   - 变通：`wsl-iscsi-watcher.sh` 每秒检查 `/sys/class/iscsi_host/host*`，无 `/sys/class/scsi_device/<n>:*` 时自动写 scan（1 秒级触发）。
3. **kind 节点 `/dev` 为独立 tmpfs**
   - 现象：宿主 devtmpfs 生成 `/dev/sde`，但 Longhorn instance-manager Pod 使用节点 `/dev`（只有 sda-sdd），`util.DuplicateDevice` 找不到源设备，报 `cannot find iSCSI device`。
   - 变通：watcher 监视宿主 `/sys/class/block/sd*` 的新 `major:minor`，对 3 个 kind 节点 `docker exec mknod /dev/sdX b major minor`（状态文件 `/run/car-monit-wsl-iscsi-synced.devices` 去重）。
4. **`/sys` 为只读**
   - 现象：Longhorn engine 写 `/sys/block/sdX/device/timeout` 报 `read-only file system`。
   - 变通：`177` 与 watcher 对 3 个 kind 节点及 `instance-manager/engine-image/share-manager` Pod 执行 `mount -o remount,rw /sys`（新建 Pod 由 watcher 每 15 秒巡检自动 remount）。

自动化脚本：
- `177-setup-wsl-iscsi-hybrid.sh`：等待节点、加载 `iscsi_tcp`、建立/校验真实 iscsid 与各节点占位进程、remount `/sys`、添加 PodCIDR 路由、启动 watcher；`INSTALL_SYSTEMD=1` 时安装并启用 `/etc/systemd/system/car-monit-wsl-iscsi-hybrid.service`（已执行，enabled；WSL 重启后自动等待 kind 节点容器后拉起）。WSL 重启后 Longhorn 相关 Pod 如为 Unknown 仍需按已有流程清理。
- `wsl-iscsi-watcher.sh`：SCSI 扫描 + 设备节点同步 + `/sys` rw 巡检，日志 `/var/log/car-monit-wsl-iscsi-watcher.log`。
- `175-install-longhorn.sh` 已改为先调用 177；`176-verify-longhorn-pvc.sh` 开头也幂等调用 177，可重复执行。

## 3. Longhorn 部署与阶段 1 验收

- 版本与兼容：chart `longhorn-1.12.2`（`appVersion v1.12.2`），K8s v1.32.2；1.13.x 要求 K8s >=1.34 不适用。新版本 helm repo 地址 `https://charts.longhorn.io`。
- 镜像预加载（解决节点直拉慢/失败）：宿主 `docker pull` 13 个镜像并 `kind load docker-image --name cilium-lab`：`longhorn-manager/engine/instance-manager/share-manager/ui/backing-image-manager:v1.12.2`、`support-bundle-kit:v1.0.5`、`csi-attacher:v4.13.0-20261028`、`csi-provisioner:v5.3.0-20261028`、`csi-node-driver-registrar:v2.18.0-20261028`、`csi-resizer:v2.3.0-20261028`、`csi-snapshotter:v8.7.0-20261028`、`livenessprobe:v2.20.0-20261028`。注意 chart version `1.12.2` 与镜像 tag `v1.12.2` 的 `v` 前缀差异（175 脚本已修正）。
- 精简 values（`longhorn-values.yaml`）：`persistence.defaultClassReplicaCount=1`、`defaultSettings.defaultReplicaCount=1`、不将 longhorn 设为默认 SC（保留 `standard` 给未迁移 PVC，迁移后 PVC 显式 `storageClassName: longhorn`）、关闭遥测/升级检查、Longhorn Manager limits 256Mi、UI 1 副本、CSI 四个 sidecar 各 1 副本（默认各 3 将多 12 Pod）。
- 验收命令与结果：`bash 176-verify-longhorn-pvc.sh`：
  - PVC `longhorn-crossnode-test` 512Mi `storageClassName=longhorn` Bound，`replicas.longhorn.io` 数量=1；
  - 节点 A `cilium-lab-worker` Pod 写入 `verify.txt` 并计算 sha256；
  - 删除 Pod 后卷 `state=detached`；
  - 节点 B `cilium-lab-worker2` 重建 Pod 读取内容与 sha256 校验通过，卷 `state=attached healthy`，`currentNodeID=cilium-lab-worker2`（replica 可在其他节点，经网络访问）；
  - `RESULT: PASS（... 副本数=1）`。
- 过程中还清理了历史测试残留（测试 Pod/PVC/未清理 Volume CR 等），当前 Longhorn 中仅存在业务迁移卷（ES×3、Kafka×3、RustFS×1）。

## 4. 阶段 2 推进与证据

### 4.1 迁移方法（`178-migrate-pvc-to-longhorn.sh`）
1. 确认 PVC 无 Pod 挂载（要求先缩容工作负载到 0）；
2. 旧 PV 置 `Retain`，记录源节点与 `hostPath`（`/var/local-path-provisioner/...`）；
3. 删除旧 PVC，新建**同名** `storageClassName: longhorn` PVC 并等待 Bound；
4. 在源节点启动 helper Pod（`redis:8.2`，含 tar/diff），挂载旧 hostPath 与新 Longhorn PVC，`tar` 复制保留权限；
5. `diff -r -x lost+found` 校验；删除新卷 `lost+found`（Kafka 必需，Longhorn ext4 自动生成会导致 Kafka 拒绝启动）；
6. 删除 helper Pod，旧 PV 保留 Released 作为回退备份（可验收后清理）。

### 4.2 ES（批次 A）
- `data-es-ha-0/1/2` 迁移至 longhorn（diff 校验通过；ES 首个卷遗留 lost+found 但 ES 忽略；其余卷已由脚本清理）。
- 更新 `es-ha` StatefulSet `volumeClaimTemplates.storageClassName=longhorn`。
- 启动 3 副本：分布 `cilium-lab-control-plane / cilium-lab-worker / cilium-lab-worker2`，`_cluster/health` **green**，3 节点在线（`_cat/nodes`）。
- 故障注入：删除 `es-ha-1`，Pod 自动重建 Ready，集群恢复 green；重建后仍打散 3 节点。

### 4.3 Kafka（批次 B）
- `data-kafka-ha-0/1/2` 迁移至 longhorn（diff 校验通过；因稀疏文件 tar 展开为 1.6G/卷，3Gi 卷内可容纳）。
- 迁移后首次启动 CrashLoop 根因：`/opt/kafka/.../lost+found` 出现非法子目录；清理 3 个 PVC 的 `lost+found` 后正常。
- 启动 3 副本：分布 3 节点；`kafka-metadata-quorum.sh describe --status` 3 voters，`LeaderId=3`；`traffic.raw.v1` 所有分区 `Isr: 1,2,3`。
- 故障注入：删除 controller leader Pod `kafka-ha-2` → Pod 重建 Ready、quorum leader 切换、`traffic.raw.v1` ISR 恢复 1,2,3；创建临时 RF3 topic `ha-verify-topic` 写入/消费成功并删除（可读写验证）。

### 4.4 Lakehouse + CDC（批次 D）
- `rustfs-data`（lakehouse ns，5Gi）迁移至 longhorn，数据 diff 校验通过；`rustfs` 不再固定 `cilium-lab-worker2`。
- `179-car-monit-batch.sh batch-data` 启动 CDC 2 + Search-sync 1 + Lakehouse（api/iceberg-rest/ingest ×2 + rustfs×1）：
  - CDC 2 Pod 分布 `cilium-lab-worker`、`cilium-lab-control-plane`（不同节点，PDB ALLOWED=1）；
  - Lakehouse Pod 分布 3 节点：`lakehouse-api`(worker, worker2)、`lakehouse-iceberg-rest`(control-plane, worker)、`lakehouse-ingest`(worker, control-plane)、`rustfs`(worker)；全部 1/1 Running。
- 注意：Lakehouse 镜像为 distroless/无 curl，healthz 无法在容器内 curl，以 Deployment Ready（readiness 探针通过）与日志（ICE-C-0096/fetch_token succeeded）确认。

### 4.5 资源修正（`180-apply-resource-recommendations.sh`，已同步清单）
| 组件 | 原 request/limit | 修正后 | 备注 |
| :--- | :--- | :--- | :--- |
| ES `es-ha` | 512Mi / 1200Mi | 768Mi / 1200Mi | StatefulSet 滚动完成 |
| Kafka `kafka-ha` | 384Mi / 640Mi | 448Mi / 768Mi | StatefulSet 滚动完成 |
| Redis Cluster | 128Mi / 640Mi | 32Mi / 128Mi | 滚动重启 6 Pod，复验 cluster_state:ok |
| CNPG `car-monit-pg-ha` | 640Mi / 1400Mi | **512Mi / 1024Mi** | 手册 256Mi 被 operator 拒绝（`requests.memory >= shared_buffers=512MB`），采用最小可行值；CNPG 3/3 Healthy 滚动完成 |
| Flink JM | 512Mi / 896Mi | 384Mi / 512Mi | 已改清单与 live（当前缩放 0） |
| Flink TM | 512Mi / 896Mi | 512Mi / 512Mi | 同上 |
| API | 384Mi / 1024Mi | 384Mi / 512Mi | rollout 完成 |
| Backend | 384Mi / 1024Mi | 448Mi / 768Mi | rollout 完成 |
| CDC | 128Mi / 512Mi | 128Mi / 256Mi | rollout 完成 |
| Search-sync | 256Mi / 900Mi | 384Mi / 512Mi | rollout 完成 |
| Front | 16Mi / 64Mi | 32Mi / 64Mi | rollout 完成 |
| Lakehouse | 256Mi / 512Mi | 256Mi / 512Mi | 保持并幂等设置 |

资源修正后复验：`kubectl get pods -A` 仅 pg-backup Completed（TTL=86400，非僵尸）；Redis 6/6 `cluster_state:ok`；CNPG 3/3 Healthy；内存使用约 7.1Gi/12Gi（available 4.9Gi），swap 仅 235Mi。

## 5. 当前运行形态与操作
- 当前（为 12GB 内存环境按手册批次策略）运行：**常驻核心集**（Redis Cluster 6、CNPG 3（同步复制）、API/Backend/Front、Longhorn、cert-manager、Gateway）+ **批次 D**（CDC 2、Search-sync 1、Lakehouse 7 Pod）；ES/Kafka/Flink 当前缩放 0（可按批次开启）。
- 批次切换：`/usr/local/bin/car-monit-batch.sh {batch-es|batch-kafka|batch-flink|batch-data|restore-core|status}`。
- 入口层（上轮 2.5）仍有效：`http://127.0.0.1:30080` / `https://127.0.0.1:30443`（Host: `car-monit.local` / `api.car-monit.local` / `backend.car-monit.local`）。
- WSL 重启后：
  1. systemd `car-monit-wsl-iscsi-hybrid.service` 自动运行 177（若未生效可手工 `bash 177-setup-wsl-iscsi-hybrid.sh`）；
  2. 清理 Unknown Pod（`kubectl delete pod --force --grace-period=0`）、执行 `136-repair-cluster-meet.sh` 修复 Redis Cluster、必要时重启 backend/CDC；
  3. Longhorn 卷重新挂载时 watcher 会自动处理 SCSI 扫描/设备节点/sys rw；如 Pod 长时间 ContainerCreating 可检查 `/var/log/car-monit-wsl-iscsi-watcher.log` 与 `/run/car-monit-wsl-iscsi-synced.devices`。

## 6. 残留项与后续计划
1. **Flink JM/TM 跨节点打散（阶段 2.3 / 阶段 4）**：Longhorn RWX 在本环境不可用（测试 PVC `longhorn-rwx-test` 已清理：Volume `attached healthy` 且 share-manager Running，但 CSI `NodeStageVolume` 挂载 NFS 超时，Pod 一直 Pending）；需按手册阶段 4 将 Flink HA/checkpoint 存储切到 RustFS S3（或引入可用 RWX/NFS），随后移除 `nodeSelector: cilium-lab-worker` 并恢复 2/2 跨节点。当前 Flink JM2/TM2 同 worker（PDB ALLOWED=1）。
2. **未迁移 PVC**：Redis Cluster 6×2Gi、CNPG 3×8Gi、`flink-ha-data` 5Gi、`car-monit-pg-backup`/`redis-backup`、legacy 未使用 PVC（`car-monit-es-data`、`car-monit-kafka-data`、`pg18-data`、`redis-data`、`redis-ha-*`）仍为 `standard`(local-path)。建议后续按维护窗口分批迁移（Redis 需停集群复制/修复，CNPG 需重建或 pg 备份恢复方案），legacy 未使用 PVC 可确认后清理；旧 Released local-path PV 保留作回退备份，确认后可清理。
3. **Longhorn 副本数**：当前为阶段 1 的 `defaultReplicaCount=1`；若需存储级节点冗余，可提高至 3（12GB WSL 下需先缩容批次并确认磁盘/内存）。
4. **ResourceQuota**：未设置（全量同时运行时 requests 约 10.2Gi > 手册 8Gi 配额；按需批次运行下硬配额会阻塞 restore-all）。
5. **Longhorn 观测/告警与备份**：未启用 Longhorn Backup/Restore 与监控面板（被缩放 0 的 monitoring 未集成），可在后续补 Prometheus 规则与 Longhorn backup target。

## 7. 本轮脚本/清单索引（`runtime-logs/wsl-kind-cilium/`）
- `175-install-longhorn.sh`、`longhorn-values.yaml`
- `176-verify-longhorn-pvc.sh`（阶段 1 验收）
- `177-setup-wsl-iscsi-hybrid.sh`、`wsl-iscsi-watcher.sh`（WSL 变通层 + systemd 单元）
- `178-migrate-pvc-to-longhorn.sh`（PVC 无损迁移）
- `179-car-monit-batch.sh`（批次脚本，已安装 `/usr/local/bin/car-monit-batch.sh`）
- `180-apply-resource-recommendations.sh`（资源修正）
- 清单更新：`k8s/23a-es-ha.yaml`、`22a-kafka-ha.yaml`、`21c-redis-cluster.yaml`、`40a-flink-ha.yaml`、`41a-flink-cdc-ha.yaml`、`42-flink-search-sync.yaml`、`10-api.yaml`、`11-backend.yaml`、`24-front.yaml`、`50-lakehouse-common.yaml`、`70-cnpg.yaml`
