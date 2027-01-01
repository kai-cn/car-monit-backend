<!--
@description car-monit WSL Kind 集群 v2.1 高可用优化落地报告（入口层 Gateway/cert-manager、PDB 覆盖、Job TTL、Redis 备份修复、CNPG 3 实例同步复制、Flink TM 2 副本）
@author Tencent Hunyuan Hy
@date 2027-01-02 00:37:35
@usage 交接/验收查阅；配套脚本 170~174、清单 k8s/60-ha.yaml、61a~61d、22-redis-backup.yaml、65-pg-backup.yaml、40a/70
@dependencies WSL openEuler-24.03-LTS-SP4、kind cilium-lab（kubeconfig /root/.kube/kind-cilium-lab.conf 或 /home/dev/.kube/config）、Cilium 1.20.6、cert-manager v1.16.2、Gateway API v1.7.1、CNPG 1.31.0
-->

# car-monit WSL Kind 高可用优化落地报告（v2.1）

落地时间：2027-01-02 00:37:35 (+08:00)，集群：`kind-cilium-lab`（context `kind-cilium-lab`，1 control-plane + 2 worker），命名空间 `car-monit`。

## 1. 落地前实际现状（与手册假设的差异）

| 项 | 实际现状 | 处理 |
| :--- | :--- | :--- |
| PDB | 已有 api/backend/front/cdc/pg-ha-primary，另有无匹配 Pod 的 `car-monit-pg18-pdb`（`maxUnavailable=0`）；缺 5 个多副本 PDB | 按手册 2.6 修正，**选择器按实际 Pod 标签而非手册示例标签** |
| Job | 4 个无 TTL 的 Completed Job（`car-monit-pg-backup-29979510`、`car-monit-pg-backup-manual`、`pg-dump-preha`、`pg-restore-preha`）；两个 CronJob 均无 `ttlSecondsAfterFinished` | 清理 4 个 Job，两个 CronJob 补 TTL/保留策略 |
| Redis 备份 | `car-monit-redis-backup` CronJob 存在，但实测**假成功**（Cluster 已 TLS，脚本未带 `--tls` 误判为单节点，`WARN single rdb failed` 仍退出 0） | 修复脚本 TLS + CA 挂载 + 失败退出非 0，手动触发验证 3 个 master RDB 产出 |
| 入口层 | 无 Gateway API CRD、无 cert-manager、Cilium 1.20.6 `gatewayAPI.enabled=false`；`monitoring/kps-grafana` 占用 NodePort 30080；monitoring/argocd/keda/kyverno 已缩 0 | 启用 Gateway API + cert-manager + 自签 CA + Gateway/HTTPRoute，迁移 Grafana NodePort 到 30090 |
| CNPG | 2 实例，但 `spec.postgresql.synchronous`（any/1/preferred）已在 PG 实际生效（`synchronous_standby_names=ANY 1 (...)`、`sync_state=quorum`）；control-plane 带 `NoSchedule` 污点导致 3 实例无法调度 | 经 CNPG `affinity.tolerations` 单独放行 control-plane，扩到 3 实例跨 3 节点 |
| Flink | JM×2、TM×1（受共享 RWO PVC local-path 限制 nodeSelector 固定 worker） | TM 扩到 2 副本（PDB 由 ALLOWED=0 → 1），跨节点打散仍受存储限制 |
| PDB 标签坑 | ES 实际标签 `app=car-monit-es-ha`、Kafka `app=car-monit-kafka-ha`、Flink JM/TM `app=car-monit-flink-ha` + `component=jobmanager/taskmanager`、Redis `app=redis-cluster` | 清单使用实际标签，脚本额外校验 selector 匹配 Pod 数 >0 |

## 2. 已落地的改造与验证

### 2.1 PDB 覆盖修正（v2.1 二.6）

- 删除 `car-monit-pg18-pdb`。
- 新增并校验 5 个 PDB，均带 `unhealthyPodEvictionPolicy: AlwaysAllow`（避免不健康 Pod 阻塞节点 drain）：
  `es-ha-pdb`(minAvailable=2)、`kafka-ha-pdb`(2)、`flink-jobmanager-pdb`(1)、`flink-taskmanager-pdb`(1)、`redis-cluster-pdb`(4)。
- 结果（`kubectl -n car-monit get pdb`）：

| PDB | MIN_AVAILABLE | ALLOWED | HEALTHY/EXPECTED |
| :--- | :--- | :--- | :--- |
| car-monit-api-pdb | 1 | 0 | 1/1 |
| car-monit-backend-pdb | 1 | 0 | 1/1 |
| car-monit-flink-cdc-pdb | 1 | 1 | 2/2 |
| car-monit-front-pdb | 1 | 0 | 1/1 |
| car-monit-pg-ha（operator 自动） | 1 | 1 | 2/2 |
| car-monit-pg-ha-primary（operator） | 1 | 0 | 1/1 |
| es-ha-pdb | 2 | 1 | 3/3 |
| kafka-ha-pdb | 2 | 1 | 3/3 |
| flink-jobmanager-pdb | 1 | 1 | 2/2 |
| flink-taskmanager-pdb | 1 | 1 | 2/2 |
| redis-cluster-pdb | 4 | 2 | 6/6 |

### 2.2 Job TTL 治理 + Redis 备份链路修复（v2.1 二.7）

- 清理 4 个无 TTL Completed Job。
- `car-monit-pg-backup`：`ttlSecondsAfterFinished=86400`（24h 审计保留）、`successfulJobsHistoryLimit=3`、`failedJobsHistoryLimit=1`、`concurrencyPolicy=Forbid`。
- `car-monit-redis-backup`：`ttlSecondsAfterFinished=3600`、`3/1`、`concurrencyPolicy=Forbid`。
- Redis 备份脚本修复：挂载 `redis-tls`（仅 `ca.crt`）到 `/tls`，所有 `redis-cli` 加 `--tls --cacert /tls/ca.crt --no-auth-warning`；逐 Pod FQDN 判断 `ROLE=master` 导出；任一 master 失败或 master 数 <3 退出非 0；`set -eu`。
- 实测手动触发 `redis-backup-verify-235053`：`mode=cluster masters=3 failed=0`，产出 `cluster-master-redis-cluster-0/1/3.rdb`（152K/303K/492K），Pod 挂载 `redis-backup` PVC；Job 已补 `ttlSecondsAfterFinished=3600`（到期自动清理）。

### 2.3 入口层（v2.1 二.5）

组件与版本：
- Gateway API **v1.7.1 standard-install.yaml**（Cilium 1.20.6 要求 `tlsroutes.v1 / backendtlspolicies.v1 / referencegrants.v1`；v1.2.0 不足；v1.7.1 standard 已包含全部所需 v1 CRD，**不要叠加 experimental-install**，会被 `safe-upgrades` ValidatingAdmissionPolicy 拒绝）。
- Cilium Helm 升级：`helm upgrade cilium cilium/cilium -n kube-system --version 1.20.6 --reuse-values --set gatewayAPI.enabled=true --set gatewayAPI.enableAlpn=true --set gatewayAPI.enableAppProtocol=true`，随后**显式 `rollout restart ds/cilium`**（仅改 ConfigMap 时 DaemonSet 不自动滚动，旧 agent 仍 `enable-gateway-api=false` 会导致 NodePort 30080 Connection reset），并检查 GatewayClass。
- cert-manager **v1.16.2**（`--server-side` 安装），`cert-manager / cainjector / webhook` 3 Pod Running；等待 webhook `caBundle` 注入后再 apply Issuer（否则 `x509: certificate signed by unknown authority`）。
- 自签 CA：`selfsigned-bootstrap` ClusterIssuer → `cert-manager/car-monit-ca` Certificate（isCA，1 年，到期前 30 天续期）→ `car-monit-ca-issuer` ClusterIssuer。
- Gateway 证书：`car-monit/car-monit-gateway-cert` → secret `car-monit-gateway-tls`（`*.car-monit.local`、`car-monit.local`，含 `tls.crt/tls.key/ca.crt`）。
- Cilium LB IPAM 池 `car-monit-gateway-pool`（`cilium.io/v2 CiliumLoadBalancerIPPool`，172.19.0.100-172.19.0.110，仅选择 Gateway Service），使 Gateway 获得地址 `172.19.0.100` 并 `Programmed=True`（否则 `AddressNotAssigned`）。
- Gateway `car-monit/car-monit-gateway`（Cilium class，HTTP 80 / HTTPS 443 Terminate）+ 3 条 HTTPRoute：`car-monit.local`→front:80、`api.car-monit.local`→api:9902、`backend.car-monit.local`→backend:9989。
- NodePort：Cilium 生成的 Service `cilium-gateway-car-monit-gateway` 固定 `80->30080`、`443->30443`（对应 kind extraPortMappings）；原 `monitoring/kps-grafana` 占用 30080，已迁移到 **30090**；`/etc/hosts` 幂等写入 3 个域名指向 127.0.0.1。

验证结果（来自 `173-verify-ha-optimization.sh`）：
- `GatewayClass cilium ACCEPTED=True`；两个 ClusterIssuer READY=True；`certificate/car-monit-gateway-cert READY=True`。
- `Gateway car-monit-gateway ADDRESS=172.19.0.100 PROGRAMMED=True`；3 条 HTTPRoute `ResolvedRefs=True`。
- HTTP 经 `http://127.0.0.1:30080`：`Host: car-monit.local /` = 200；`Host: api.car-monit.local /base/gantry/listAll` = 200（真实业务数据）；`Host: backend.car-monit.local /captchaImage` = 200。
- HTTPS 经 `https://127.0.0.1:30443`（CA 证书校验、`--resolve`）：front = 200，api `/base/gantry/listAll` = 200。
- 说明：api 镜像 `car-monit/api:jib-cb69a3ff` **未实现 `/healthz`**（Spring 404），按手册“200 或应用健康的响应”改用真实业务端点验证链路；Gateway 路由本身正常（404 来自 API 应用）。

### 2.4 附加 HA 提升（独立判断）

- **CNPG 3 实例 + 同步复制 + 跨 3 节点**：通过 `spec.affinity.tolerations` 仅对 CNPG Pod 放行 `node-role.kubernetes.io/control-plane:NoSchedule`，`instances: 3`；实测 3 Pod 分布 `worker2 / worker / control-plane`，3 个 8Gi PVC Bound；`synchronous_commit=on`、`synchronous_standby_names=ANY 1 ("car-monit-pg-ha-2","car-monit-pg-ha-3")`、两个 standby 均 `streaming|quorum`；operator 自动维护 PDB `car-monit-pg-ha`（ALLOWED=1）与 `car-monit-pg-ha-primary`。
- **Flink TaskManager 2 副本**：`deployment/flink-taskmanager replicas=2`，PDB `ALLOWED=1`；受共享 RWO local-path PVC 限制（`nodeSelector: cilium-lab-worker`），JM/TM 仍同在 worker 节点，跨节点打散需 v2.0 阶段 4 迁移 RustFS S3/RWX 存储（未在本轮实施）。

### 2.5 验收门总结果

`bash runtime-logs/wsl-kind-cilium/173-verify-ha-optimization.sh` → **RESULT: PASS**：
- 入口层（GatewayClass/Issuer/Certificate/Gateway/HTTPRoute/HTTP 200/HTTPS CA 200）全部 PASS；
- 5 个新增 PDB 就位且 ALLOWED 符合预期、pg18-pdb 已清理、5 个保留 PDB 存在；
- 两个 CronJob TTL=86400/3600、SUCCESS_LIMIT=3、FAIL_LIMIT=1、CONCURRENCY=Forbid；无无 TTL Job；
- Redis 备份 CronJob、PVC Bound、备份 Job 成功产出；
- CNPG 3 实例跨 3 节点 + 同步复制（2 standby quorum）；Flink TM 2 副本；
- `car-monit` 全部 Pod Running 且 Ready；节点内存约 control-plane 1.9Gi / worker 4.0Gi / worker2 4.6Gi。

## 3. 脚本与清单索引（均在 `runtime-logs/wsl-kind-cilium/`）

| 类型 | 文件 | 说明 |
| :--- | :--- | :--- |
| 脚本 | `170-pdb-coverage-fix.sh` | 删除 pg18-pdb + apply 60-ha.yaml + selector 匹配校验 |
| 脚本 | `171-job-ttl-governance.sh` | 清理僵尸 Job + apply 两个备份 CronJob + 手动触发 Redis 备份验证 |
| 脚本 | `172-entry-gateway-layer.sh` | 安装 Gateway API v1.7.1 / 升级 Cilium 并重启 agent / cert-manager / CA / 证书 / Gateway+Routes / LB IPAM / NodePort / HTTP(S) 验证 |
| 脚本 | `173-verify-ha-optimization.sh` | v2.1 全量验收门 |
| 脚本 | `174-ha-scale-tm-cnpg3.sh` | Flink TM 2 副本 + CNPG 3 实例跨节点同步复制 |
| 清单 | `k8s/60-ha.yaml` | 全量 PDB（实际标签 + unhealthyPodEvictionPolicy） |
| 清单 | `k8s/61a-cert-manager-issuers.yaml` | 自签 CA 引导与 ClusterIssuer |
| 清单 | `k8s/61b-gateway-cert.yaml` | Gateway 证书 |
| 清单 | `k8s/61c-gateway-routes.yaml` | Gateway + 3 HTTPRoute |
| 清单 | `k8s/61d-cilium-lb-pool.yaml` | Cilium LB IPAM 地址池 |
| 清单 | `k8s/22-redis-backup.yaml` | 修复后的 Redis 备份脚本/CronJob（TLS + TTL） |
| 清单 | `k8s/65-pg-backup.yaml` | PG 备份 CronJob（TTL=86400、history 3/1） |
| 清单 | `k8s/40a-flink-ha.yaml` | TM replicas 2 注释与配置 |
| 清单 | `k8s/70-cnpg.yaml` | CNPG instances 3 + control-plane toleration |

## 4. 运维要点与踩坑记录

1. **Cilium 启用 Gateway API 必须重启 agent**：Helm 升级可能只改 `cilium-config` 不改 DaemonSet Pod 模板，需 `kubectl -n kube-system rollout restart ds/cilium`，否则 `config-drift-checker` 持续报 `enable-gateway-api actual=false`、NodePort 连接被 reset。
2. **Gateway API 版本**：Cilium 1.20.6 需要 `tlsroutes.v1 / backendtlspolicies.v1 / referencegrants.v1`，必须用 v1.7.1 **standard** CRD；叠加 v1.7.1 experimental 会被 `safe-upgrades.gateway.networking.k8s.io` VAP 拒绝。
3. **Gateway 地址**：Kind 无云 LB 控制器，须有 `CiliumLoadBalancerIPPool`，否则 Gateway 停在 `AddressNotAssigned/Programmed=False`（即使 Service/HTTPRoute 已生成）。
4. **cert-manager 竞态**：安装后需等 webhook caBundle 注入（cainjector）再 apply Issuer/Certificate，脚本已内置等待与重试。
5. **nodePort 冲突**：`kps-grafana` 原占 30080，已改 30090；查看端口：`kubectl -n car-monit get svc cilium-gateway-car-monit-gateway -o jsonpath='{.spec.ports[*].nodePort}'`。
6. **Redis 备份**：Cluster 使用 TLS（6379），客户端必须 `--tls --cacert /tls/ca.crt`；修复前 Job 失败仍成功退出造成“备份假成功”，现脚本失败退出非 0，且 `masters>=3` 且 `failed=0` 才算成功。
7. **WSL 重启后恢复**：
   - Redis Cluster 可能 `cluster_state:fail`（Pod IP 变），执行 `bash 136-repair-cluster-meet.sh`（root 需 `export KUBECONFIG=/root/.kube/kind-cilium-lab.conf` 或使用 dev 账号）→ 6/6 `ok`；
   - 大量 Pod 可能 `Unknown`，按 `kubectl get pods -A` 中 `Unknown` 逐个 `delete pod --force --grace-period=0`，控制器重建；
   - Redis 修复后如 backend/CDC 仍 CrashLoop（`CLUSTERDOWN` / PG 连接终止），`kubectl -n car-monit rollout restart deploy/car-monit-backend deploy/car-monit-flink-cdc`；
   - CNPG 变更 `affinity.tolerations` 会触发 CNPG 实例滚动重启（连接会短暂中断，CDC 报 `terminating connection due to administrator command` 退出码 2），属正常滚动；完成后再 restart CDC 即可恢复。
8. **WSL 资源约束**：11-12GB / 4-6 vCPU 全量运行时内存约 10GB，WSL 曾出现高负载短暂无响应；建议变更/重启阶段串行执行，避免同时触发大量 Pod 重建。若需长期稳定，按 v2.0 建议迁到 ≥16GB 或 K3s 真机，或使用批次启停脚本。

## 5. 未完成 / 后续建议（按优先级）

1. **Flink HA 跨节点打散**：JM/TM 因共享 RWO PVC（local-path）固定 `cilium-lab-worker`，建议阶段 4 迁移 NAS/RustFS S3 或 RWX 存储后移除 nodeSelector 与 `Recreate` 策略，实现真跨节点 HA。
2. **Lakehouse RustFS 单副本**：`lakehouse/rustfs` 为 1 副本（PVC 5Gi），是 Lakehouse 数据面单点；建议升级为多副本/纠删码或依赖 S3 兼容 HA 存储。
3. **v2.0 资源推荐表**：本集群当前 requests 未按手册表逐项调整（总 requests ~9.1Gi，调度与运行正常，实际内存 ~10GB；调整会触发 ES/Kafka/Redis/CNPG/Flink 全量滚动，风险大于收益），如后续扩容或出现驱逐，再按表分批调整 requests/limits 并评估 ResourceQuota（注意当前全量 requests 已超过手册 8Gi 配额）。 
4. **etcd 单成员**：Kind control-plane 内 etcd 为单成员 Static Pod，quorum HA 与 etcd 快照备份演练仍留在 K3s 3 Server 生产阶段（kind 阶段可执行 `etcdctl snapshot save/status` 验证流程）。
5. **入口层扩展**：Grafana/Argo CD/Lakehouse 等命名空间可继续按同构 Gateway/HTTPRoute 暴露（跨命名空间需 `allowedRoutes.namespaces.from: All` + ReferenceGrant 或新增 Gateway）。

## 6. 复用命令速查

```bash
# root 下统一 kubeconfig（本机 kind）
export KUBECONFIG=/root/.kube/kind-cilium-lab.conf
# 或 dev 用户（默认上下文即 kind-cilium-lab）
sudo -u dev kubectl config get-contexts

# 落地/修复（按需）
bash runtime-logs/wsl-kind-cilium/170-pdb-coverage-fix.sh
bash runtime-logs/wsl-kind-cilium/171-job-ttl-governance.sh
bash runtime-logs/wsl-kind-cilium/172-entry-gateway-layer.sh
bash runtime-logs/wsl-kind-cilium/174-ha-scale-tm-cnpg3.sh
bash runtime-logs/wsl-kind-cilium/173-verify-ha-optimization.sh

# 入口访问验证
curl -sS -H 'Host: car-monit.local' http://127.0.0.1:30080/ -o /dev/null -w '%{http_code}\n'
curl -sS -H 'Host: api.car-monit.local' http://127.0.0.1:30080/base/gantry/listAll -o /dev/null -w '%{http_code}\n'
curl -sS -H 'Host: backend.car-monit.local' http://127.0.0.1:30080/captchaImage -o /dev/null -w '%{http_code}\n'
```
