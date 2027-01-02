<!--
@description car-monit WSL Kind 3master+3worker 控制面高可用部署方案（配置、数据导出、重建流水线、实测坑回写）与未完成任务收尾记录
@author Tencent Hunyuan Hy
@date 2027-01-03 00:55:00
@usage 交接/维护窗口执行查阅；配套 kind-config-ha.yaml、192/193/194/195 脚本、OPS-KIND-CARMONIT.md 6.9 节
@dependencies kind v0.27.0+、WSL Docker、Cilium 1.20.6、Longhorn 1.12.2、CNPG 1.31.0、Kafka 4.4.0
-->

# Kind 3master + 3worker 高可用部署方案与收尾记录

## 1. 方案组成
| 产物 | 说明 | 状态 |
| :--- | :--- | :--- |
| `kind-config-ha.yaml` | 3 control-plane + 3 worker，etcd 3 成员 quorum、API Server 3 副本；禁用默认 CNI/kube-proxy，Cilium 1.20.6 接管；podSubnet 10.42.0.0/16，30080/30443 映射到首控制面 | 已编写、语法校验通过 |
| `192-export-cluster-data.sh` | 重建前导出 traffic 37M custom dump + globals + Redis 6 RDB/nodes.conf + Kafka/ES 清单 + live YAML 到 `/srv/car-monit/migrate/latest` | **已实机执行成功**（40M） |
| `193-redeploy-kind-ha.sh` | 重建流水线 A~J：删旧集群 → 建 6 节点 → Cilium+入口 → Longhorn → CNPG+数据恢复 → 基础设施与应用 → 收敛+验证 → etcd 备份切换 | 语法校验 + dry-run 通过；默认 dry-run，`EXECUTE=1` 才执行破坏性步骤 |
| `144/175/177/179/186/190/car-monit-etcd-backup.sh` | 全部参数化 `CTX`/`CLUSTER_NAME`，可同时服务 `cilium-lab` 与 `cilium-ha` | 已落地 |

## 2. 控制面 HA 语义
- 3 control-plane 由 kubeadm 自动生成 3 成员 etcd quorum（容忍 1 节点失联仍可写）与 3 份 kube-apiserver/controller-manager/scheduler（Leader Election）。
- 对应数据面：Longhorn 当前 `defaultReplicaCount=1`，如需存储级 3 副本须在 6 节点上另行调整；CNPG 恢复 HA 用 `179 restore-ha`（3 实例同步复制）；Redis Cluster 6 可跨 6 节点打散。
- 内存预算：12GB WSL 下 6 节点系统组件较现网（1CP+2W）约 +1.5~2GiB，执行重建前需 `free -m available >= 2600Mi` 并按需缩容业务。

## 3. 实测回写流水线的 4 个坑
1. **ResourceQuota 误伤 initContainer**：`car-monit-quota` 连 `pvc-chown` 等 initContainer 一起统计，未声明 requests/limits 会被拒导致 Redis Pod 无法创建 → 先用 `194-fix-quota-limitrange.sh` 建命名空间 `LimitRange` 默认值（64Mi/25m → 256Mi/250m）。
2. **CNPG 重建后缺 iceberg 库/角色**：`traffic` dump 不含 `iceberg` 库，且 `lakehouse-catalog-db` Secret 键名为 `username`/`password` → 按 Secret 重建 `iceberg` 角色与库，否则 `iceberg-rest` 报 `FATAL: password authentication failed for user "iceberg"`。
3. **Kafka 单副本不能缩 3-voter StatefulSet**：`22a-kafka-ha.yaml` 的 `KAFKA_CONTROLLER_QUORUM_VOTERS` 硬编码 3 节点，缩至 1 会 `UnknownHostException: kafka-ha-1/2` 崩溃 → 单副本必须用独立单 voter 部署 `22-kafka.yaml`（`144-kafka-mode.sh single`，voters=`1@127.0.0.1:9093`、RF1）。
4. **WSL 重启恢复**：Longhorn 变通层需重跑 `177`、清 Unknown Pod、`136` 修复 Redis meet、`195-recover-post-restart.sh` 一键收尾。

## 4. 未完成任务收尾记录
- **Kafka 1 真正落地**：`144-kafka-mode.sh single` 切换至 `car-monit-kafka`（单 voter）1/1 Running，`kafka-ha` StatefulSet 缩 0，Service 选择器切至单节点；`179 batch-small` / `restore-ha` 与 `186` 验收断言已同步。
- **运行形态终检 `186-verify-small-runtime.sh` RESULT: PASS**：Redis 6 ok、CNPG 1(128MB/Longhorn)、Kafka 单节点 1、Flink JM/TM 各 1、Lakehouse 1×4、API/Backend/Front 1、ES/CDC/Search-sync 0、ResourceQuota 8Gi、Gateway HTTP/HTTPS 200、全部 Pod Running/Completed、内存 7.4G/12G。
- **证据刷新**：`187-capture-evidence.sh` 最新快照（27 文件）已更新，`evidence/migrate-export.txt` 已生成。

## 5. 执行与剩余项
- 维护窗口执行 3master+3worker 重建：`EXECUTE=1 bash 193-redeploy-kind-ha.sh`（会先删 `cilium-lab`，务必确认 `/srv/car-monit/migrate/latest` 导出件完整）。
- 仍开放：`flink-ha-data` 共享 PVC 跨节点（RWX/S3，阶段 4）、Longhorn `defaultReplicaCount=1`、Longhorn Backup/监控告警（monitoring 缩 0）。
