<!--
@description car-monit Kind 集群运维命令手册（Windows 访问入口 / PG 连接 / 日常运维 / 备份恢复 / 造数验证 / 清理与 WSL 磁盘回收）
@author Tencent Hunyuan Hy
@date 2027-01-02 04:05:00
@usage 按章节查阅并复制命令执行；所有 kubectl 命令已带 --context kind-cilium-lab
@dependencies kind 集群 cilium-lab、kubectl/helm、WSL 内 docker、/srv/env/wsl-prod.env
-->

# car-monit Kind 集群运维命令手册

约定：`CTX=kind-cilium-lab`，命名空间 `car-monit`。数据库密码等机密一律从 `/srv/env/wsl-prod.env` 读取，禁止写入文档/仓库。

## 1. Windows 访问入口

### 1.1 浏览器访问 front 并登录系统

```powershell
# Windows PowerShell（WSL 运行中执行）
wsl -d openEuler-24.03-LTS-SP4 -- kubectl --context kind-cilium-lab -n car-monit port-forward svc/car-monit-front 18080:80
# 然后浏览器打开 http://localhost:18080
```

登录：账号 `admin`，密码为测试基准密码（见 api 仓库 `deploy/repro/21_verify_backend.py` 内记录），验证码为图片算术题，人工输入即可。登录态由 backend 写入共享 Redis，两个 backend 副本均可校验。

> 说明：本机 WSL 为 mirrored 网络且 `firewall=true`，`localhost:<port>` 仅对 **WSL 内监听 127.0.0.1 的进程**（kubectl port-forward 即是）可从 Windows 直接访问；Docker 发布端口（如 NodePort/docker -p）从 Windows 访问会超时，属已知限制。

### 1.2 Windows 直连 PostgreSQL 高可用主库（库 traffic，schema jl_data01/carmonit/ctl）

```powershell
# 端口转发（任一 Windows 终端保持运行；目标为 CNPG 主库读写服务 -rw，自动跟随 primary 切换）
wsl -d openEuler-24.03-LTS-SP4 -- kubectl --context kind-cilium-lab -n car-monit port-forward svc/car-monit-pg-ha-rw 15432:5432
```

- 连接参数：`host=127.0.0.1  port=15432  db=traffic  user=postgres`
- 密码：取 `/srv/env/wsl-prod.env` 中 `SPRING_DATASOURCE_DRUID_MASTER_PASSWORD`（与集群 `car-monit-pg-ha-superuser` Secret 同值，由 `enableSuperuserAccess: true` 同步到 postgres 角色）
- 客户端：DBeaver/pgAdmin/Navicat 任选；命令行可用 `wsl psql "postgresql://postgres:<密码>@127.0.0.1:15432/traffic"`
- 只读查询可连 `svc/car-monit-pg-ha-ro 5432`（指向副本，当前仅 `app` 角色有不落库密码的 `-app` Secret）；旧 `car-monit-pg18` 已缩容至 0（PVC 保留回滚）
- Redis/ES/Kafka/api/backend 同理：`port-forward svc/car-monit-redis 16379:6379`、`svc/car-monit-es 19200:9200`、`svc/car-monit-api 19902:9902`、`svc/car-monit-backend 19989:9989`

### 1.3 常用就绪探活

```bash
CTX=kind-cilium-lab
kubectl --context $CTX -n car-monit get pods,svc,pdb
curl -s http://127.0.0.1:18080/prod-api/captchaImage | head -c 60   # 经 port-forward
```

## 2. 日常运维

```bash
# 组件状态 / 版本
kubectl --context $CTX -n car-monit get deploy,sts,pods -o wide
kubectl --context $CTX -n car-monit get pdb

# 日志
kubectl --context $CTX -n car-monit logs deploy/car-monit-api --tail=200 -f
kubectl --context $CTX -n car-monit logs deploy/car-monit-backend --tail=200 -f
kubectl --context $CTX -n car-monit logs deploy/car-monit-flink-job --tail=100 -f

# 重启 / 扩缩
kubectl --context $CTX -n car-monit rollout restart deploy/car-monit-api
kubectl --context $CTX -n car-monit scale deploy/car-monit-api --replicas=2   # HA 态即 2
kubectl --context $CTX -n car-monit rollout undo deploy/car-monit-api         # 回滚上一版

# 升级镜像（新镜像需先 docker build + kind load）
kind load docker-image --name cilium-lab car-monit/api:jib-<新sha>
kubectl --context $CTX -n car-monit set image deploy/car-monit-api api=car-monit/api:jib-<新sha>

# 进 CNPG 主库执行 SQL（primary 可能为 -1 或 -2，先查 .status.currentPrimary）
PRIM=$(kubectl --context $CTX -n car-monit get cluster car-monit-pg-ha -o jsonpath='{.status.currentPrimary}')
kubectl --context $CTX -n car-monit exec -it "$PRIM" -c postgres -- psql -U postgres -d traffic

# CNPG 集群状态 / 切换主库 / 复制状态
kubectl --context $CTX -n car-monit get cluster car-monit-pg-ha -o wide
kubectl --context $CTX -n car-monit exec "$PRIM" -c postgres -- psql -U postgres -Atc "select application_name,state,sync_state,sent_lsn,replay_lsn from pg_stat_replication"
kubectl --context $CTX -n cnpg-system logs deploy/cnpg-controller-manager --tail=50
```

## 3. 造数与全链路验证

```bash
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
# 产出 1 万轨迹（默认 --start=2026-12-31T16:00:00Z，可改 43-simulator-job.yaml）
bash $BASE/48-run-produce-10k.sh
# 消费进度 / 落库 / Outbox→ES 指标
bash $BASE/49-check-pipeline.sh
# 23 项断言全链路验收（报告 fullchain-10k-report.txt）
bash $BASE/50-verify-fullchain.sh
```

ES 索引重建（ES 数据丢失/切换 PVC 后）：确认 `search-sync-v2-*` topic 数据仍在保留期内 → 停 `car-monit-flink-search-sync` → `kafka-consumer-groups.sh --reset-offsets --to-earliest --execute` → 重启；若数据已被 6h 保留清除，重跑一次 produce 即可（参照 `66-reproduce-for-es.sh`；search-sync topic 保留期已调整为 24h）。

## 4. 备份与恢复

```bash
# 每日 10:30（北京时间）CronJob 自动备份；手动触发：
kubectl --context $CTX -n car-monit create job --from=cronjob/car-monit-pg-backup car-monit-pg-backup-manual
kubectl --context $CTX -n car-monit wait --for=condition=complete job/car-monit-pg-backup-manual --timeout=600s
kubectl --context $CTX -n car-monit logs job/car-monit-pg-backup-manual | tail -5   # 见 traffic-*.dump 列表

# 恢复（示例：灌入新库/覆盖前先二次确认）
# 目标库为 CNPG 主库读写服务 car-monit-pg-ha-rw:5432，口令取 secret car-monit-pg-ha-superuser 的 password 键
pg_restore -h car-monit-pg-ha-rw -p 5432 -U postgres -d traffic --no-owner --no-privileges -j 2 /backup/traffic-xxx.dump
```

备份文件在 PVC `car-monit-pg-backup`（5Gi，保留 7 天）。恢复属高危操作，执行前必须二次确认。

## 5. WSL / Kind 集群生命周期

```bash
# 节点容器 restart=unless-stopped，且 systemd 服务 kind-node-ips.service 会在开机后
# 把节点 IP 固定为 cp=172.19.0.4 / worker=172.19.0.3 / worker2=172.19.0.2（kubeadm 证书绑定 .4）
wsl --shutdown          # 停止（所有服务随宿主停止）
wsl -d openEuler-24.03-LTS-SP4 -- bash -c "systemctl status docker kind-node-ips"
# 恢复后等待 Pod 就绪（首次约 2-5 分钟）
kubectl --context $CTX get pods -A | grep -vE 'Running|Completed'

# 彻底下线整个 car-monit 栈（谨慎：会删除 PG/Kafka PVC 数据）
kubectl --context $CTX delete namespace car-monit
```

> 教训记录：WSL 异常重启后 docker 网桥 IP 可能漂移，kubeadm apiserver 端点固定为 `172.19.0.4:6443`；若出现大量 Pod `Unknown`/CNI 失败，先核对 control-plane 实际 IP 是否为 .4，再删除卡死 Pod（脚本 `57b/59/59b`）。

## 6. 高可用与生产化配置（当前 12GB WSL 资源下已实施）

- **api ×2**：`pro-business-api` 自带 PG advisory lock 选主（`scheduler.leader`，`LeaderOnlyAspect`），`@LeaderOnly` 任务仅在主副本执行；无状态查询水平扩展安全。
- **backend ×2**：RuoYi 会话在共享 Redis；工程未启用 `@EnableScheduling`（`TrafficMetricsAlertTask` 不会触发），`carmonit.sys_job` 为空（quartz 无任务）；MyBatis-Plus 雪花 ID 按 workerId 自动区分。若后续启用 quartz 任务，需先开 quartz 集群模式或接入 ShedLock。
- **front ×2**：topologySpread 按 hostname 软打散。
- **PDB**：api/backend/front `minAvailable=1`；PG 已由 CNPG 管理，不再使用单实例 PDB。
- **数据库高可用（CNPG）**：CloudNativePG operator v1.31.0 + Cluster `car-monit-pg-ha`（2 实例，同步复制 `method=any/number=1/dataDurability=preferred`，主库读写服务 `-rw` / 只读 `-ro` / 全实例 `-r`，Pod 反亲和跨 worker 节点，`enableSuperuserAccess: true`）。实测强制删除主 Pod 后 17s 切主、数据零丢失、应用自动恢复；旧 `car-monit-pg18` 已缩容至 0 并保留 PVC 回滚。详见同目录 `PG-HA-KIND.md`。
- **持久化**：PG（CNPG 2×8Gi）与 Kafka PVC=local-path；ES/Redis 已由 emptyDir 改为 PVC（ES 5Gi、Redis 2Gi AOF）。
- **备份**：PG 每日 `pg_dump -Fc`（目标 `car-monit-pg-ha-rw:5432`，Secret `car-monit-pg-ha-superuser`）→ 独立 PVC，保留 7 天。
- **安全加固**：api/backend/front/备份 Job `automountServiceAccountToken: false`。
- **单节点资源限制下的明确边界**：Kafka/ES/Redis 仍为单实例（WSL 11-12GB/6vCPU 无法承载多副本仲裁）；PG 已具备双实例自动故障切换，其余中间件的高可用需迁移到独立主机或云托管。

## 6.1 WSL CPU 异常与旧宿主服务清理（2027-01-01 已处理）

- **根因 1（主因）**：历史宿主 systemd 服务 `car-monit-backend.service` / `car-monit-api.service` 仍指向旧宿主 PG `127.0.0.1:5433`（该容器已迁入 Kind 并停用），启动即 `Connection refused` 崩溃，`Restart=on-failure` 每 ~5s 重启一次（累计 NRestarts 651 / 755），每次 JVM 启动瞬时占 200%+ CPU 并把日志写到 55M/63M。修复：`sudo systemctl stop car-monit-backend car-monit-api && sudo systemctl disable ...`（全栈已运行在 Kind，宿主 9902/9989 不再需要）。**勿重新 enable 这两个宿主服务**。
- **根因 2**：`car-monit-pf.service` 旧脚本用 `wait -n` + 全杀重起 4 条 port-forward，任一子进程退出后被终止通知触发空转（约 14% CPU 常数占用）。修复（脚本 `97-fix-cpu.sh`）：改为每端口独立守护 `supervise`，单条退出只自身 2s 退避重启，日志写 `/tmp/car-monit-pf.log`。
- **效果**（证据 `cpu-diag-before.txt` / `cpu-diag-after.txt`）：load 1min `3.92→1.05`（5min `6.74→3.45`），CPU idle `74.0%→87.3%`，`car-monit-pf` 15s CPU `0s`，四个端口 18080/15432/19902/19989 监听稳定且应用探活 200。
- 排查入口：`systemctl show <unit> -p NRestarts -p ActiveState -p SubState`、`ps -eo pcpu,comm --sort=-pcpu | head`、`docker stats --no-stream`、`cat /tmp/car-monit-pf.log`。

## 6.2 Redis 高可用与统一接入（2027-01-02 已实施）

- **拓扑**：`redis-ha` StatefulSet（2 实例：1 主 1 从，各 2Gi PVC，AOF everysec + RDB，`maxmemory 384mb` / `volatile-lru`）+ `redis-sentinel` StatefulSet（3 哨兵，quorum=2，down-after 5s）；逻辑主名 `car-monit-master`。清单 `k8s/21a-redis-ha.yaml` / `21b-redis-sentinel.yaml`，旧单实例 `car-monit-redis` 已缩 0（PVC 保留回滚）。
- **统一接入**：api/backend 都用 Spring Boot Sentinel 属性（env `SPRING_DATA_REDIS_SENTINEL_MASTER` + `SPRING_DATA_REDIS_SENTINEL_NODES`，无 host/port）；Flink `RedisLiveTrailSink` 用 `--redis.sentinel.master/--redis.sentinel.nodes`（Lettuce `MasterReplica` 自动跟随主库）；api 实时轨迹读取已移除 `isLocalhost` 的集群/单机双路径，统一走 Spring Data Redis。
- **运维命令**：
  ```bash
  CTX=kind-cilium-lab; NS=car-monit
  kubectl --context $CTX -n $NS exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL get-master-addr-by-name car-monit-master
  kubectl --context $CTX -n $NS exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL ckquorum car-monit-master
  kubectl --context $CTX -n $NS exec redis-ha-0 -- redis-cli ROLE   # master/slave 角色
  kubectl --context $CTX -n $NS exec redis-ha-0 -- redis-cli INFO replication | grep -E 'role|connected_slaves|master_link_status'
  # 只在主库执行写操作：先按 SENTINEL get-master-addr 映射到 Pod IP
  ```
- **实测**：强杀主库 Pod，Sentinel 7~12s 切主，在线应用 backend 登录 12s 内自动恢复、api 查询无中断；AOF/RDB 持久化与切回数据完整；切换后功能复验 8/8 通过。详见同目录 `REDIS-UNIFIED-HA.md`。
- **登录 500 说明**：业务异常（验证码错误/失效、用户名或密码错误等）现在回显明确中文提示（`code=500` 是 RuoYi 业务失败约定，前端按 msg 展示），不再是“系统异常，请联系管理员”；修复在 backend `GlobalExceptionHandler`（镜像 `jib-656be1f3`）。

## 6.3 Redis Cluster 生产模式与本地单节点模式（2027-01-02 已实施）

- **两种模式共存，由 `redis-client-config` ConfigMap + `redis-client-auth` Secret 统一切换**：
  ```bash
  bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/132-switch-redis-mode.sh cluster  # 生产：6 节点 Cluster（当前）
  bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/132-switch-redis-mode.sh single   # 本地开发：单节点
  ```
- **Cluster 模式**（`k8s/21c-redis-cluster.yaml`）：StatefulSet `redis-cluster-0..5`（3 主 3 从，16384 槽），每节点 2Gi PVC、AOF everysec + RDB、`maxmemory 384mb/volatile-lru`、`requirepass/masterauth`（密码存 `/srv/env/wsl-prod.env` 的 `REDIS_PASSWORD`，不落仓库）；Sentinel/旧单实例 StatefulSet/Deployment 均已缩 0（PVC 保留回滚）。
- **应用接入**：api/backend/flink-job 均通过 `envFrom` 注入 `redis-client-config` + `redis-client-auth`；api 镜像 `jib-cb69a3ff`、flink-tools 镜像 `kind-cluster`；实时轨迹键为同 slot 哈希标签 `trail:live:{plate}:{cid}` / `trail:live:plate:{plate}:active`（API 兼容旧键）。
- **Cluster 全停恢复**：scale 0→6 后 Pod IP 变化会导致 `CLUSTERDOWN`，`132` 已自动执行 `136-repair-cluster-meet.sh`（全互为 `CLUSTER MEET` 刷新地址）秒级恢复；也可手动运行 136。
- **备份**：`kubectl -n car-monit create job --from=cronjob/car-monit-redis-backup car-monit-redis-backup-manual`（每日 03:00 自动，Cluster 逐 master 导出 RDB 到 PVC `redis-backup`，保留 7 份）。
- **实测**：6 节点 `cluster_state:ok/slots 16384`；`CLUSTER FAILOVER` 副本升主 0s、3 主 3 从、登录 0s 恢复（脚本 139，7/7）；单节点切换后登录/接口正常；备份 Job 成功产出 3 个 RDB。详见 `REDIS-UNIFIED-HA.md` 第 6 节。

## 6.4 v2.1 高可用优化（2027-01-02 已实施，详见 HA-OPTIMIZATION-V2.1-REPORT.md）

- **入口层（Cilium Gateway API + cert-manager + 自签 CA）**：
  - 版本：Gateway API v1.7.1 **standard** CRD（含 tlsroutes/backendtlspolicies/referencegrants v1，勿叠加 experimental，`safe-upgrades` VAP 会拒绝）；Cilium helm 开启 `gatewayAPI.enabled=true` 后**必须 `kubectl -n kube-system rollout restart ds/cilium`**；cert-manager v1.16.2 + 自签 CA（`selfsigned-bootstrap` → `car-monit-ca` → `car-monit-ca-issuer`）；Gateway 证书 secret `car-monit-gateway-tls`（`*.car-monit.local`）。
  - 地址：`CiliumLoadBalancerIPPool car-monit-gateway-pool`（172.19.0.100-110，仅选 Gateway Service）使 Gateway `ADDRESS=172.19.0.100 / PROGRAMMED=True`。
  - 路由：Gateway `car-monit/car-monit-gateway` 监听 80/443；HTTPRoute `car-monit.local`→front:80、`api.car-monit.local`→api:9902、`backend.car-monit.local`→backend:9989；Service `cilium-gateway-car-monit-gateway` NodePort **30080/30443**（原 `monitoring/kps-grafana` 已迁移至 30090）。
  - 访问：`/etc/hosts` 已加 `127.0.0.1 car-monit.local api.car-monit.local backend.car-monit.local`；验证 `curl -H 'Host: car-monit.local' http://127.0.0.1:30080/` → 200，HTTPS 用 `--cacert`（secret `ca.crt`）访问 `https://127.0.0.1:30443` → 200。
  - 注：api 镜像无 `/healthz`（404 来自应用），健康验证用真实业务端点 `Host: api.car-monit.local` 访问 `/base/gantry/listAll` → 200。
  - 脚本：`172-entry-gateway-layer.sh`；清单 `k8s/61a~61d`。
- **PDB 覆盖**：删除 `car-monit-pg18-pdb`；新增 `es-ha-pdb`(2)、`kafka-ha-pdb`(2)、`flink-jobmanager-pdb`(1)、`flink-taskmanager-pdb`(1)、`redis-cluster-pdb`(4)，均 `unhealthyPodEvictionPolicy: AlwaysAllow`；实际 Pod 标签为 `app=car-monit-es-ha / car-monit-kafka-ha / car-monit-flink-ha+component / redis-cluster`；脚本 `170-pdb-coverage-fix.sh`，清单 `k8s/60-ha.yaml`。
- **Job TTL**：`car-monit-pg-backup` TTL=86400、`car-monit-redis-backup` TTL=3600，均 history 3/1、`concurrencyPolicy=Forbid`；4 个历史僵尸 Job 已清理；脚本 `171-job-ttl-governance.sh`。
- **Redis 备份修复**：Cluster 为 TLS，脚本原未带 `--tls` 导致假成功；现挂载 `redis-tls` 的 `ca.crt`，逐 master 导出，任一失败退出非 0；实测 3 个 master RDB 产出成功。
- **CNPG 3 实例 + 同步复制**：`instances: 3` + `spec.affinity.tolerations` 仅对 CNPG 放行 control-plane 污点，3 实例分布 worker2/worker/control-plane，`synchronous_standby_names=ANY 1 (...)`、2 个 standby `quorum`；PDB 由 operator 自动维护 `car-monit-pg-ha` / `car-monit-pg-ha-primary`。
- **Flink TaskManager 2 副本**：`flink-taskmanager` replicas=2，PDB ALLOWED=1；因共享 RWO local-path PVC 仍与 JM 同固定 `cilium-lab-worker`（跨节点需阶段 4 迁 S3/RWX）。
- **验收**：`bash runtime-logs/wsl-kind-cilium/173-verify-ha-optimization.sh` → `RESULT: PASS`。
- **WSL 重启恢复补充**：`Unknown` Pod 强制删除重建；Redis `cluster_state:fail` 跑 `136-repair-cluster-meet.sh`；backend/CDC 因 Redis 或 CNPG 滚动中断 CrashLoop 时 `rollout restart deploy/car-monit-backend deploy/car-monit-flink-cdc`。

## 6.5 Longhorn 落地与阶段 2 迁移（2027-01-02，详见 HA-OPTIMIZATION-V2.0-LONGHORN-REPORT.md）

- **Longhorn**：chart `1.12.2`（K8s 1.32.2 兼容；1.13.x 要求 >=1.34），`longhorn-system`，3 节点 `nodes.longhorn.io` Ready，3 instance-manager，StorageClass `longhorn` numberOfReplicas=1（非默认 SC）。镜像已 kind load；部署脚本 `175-install-longhorn.sh`，values `longhorn-values.yaml`。
- **WSL 内核 iSCSI 阻塞与变通（关键）**：WSL 内核 iSCSI netlink 不支持非 init netns（节点内 iscsid `sendmsg: bug? ctrl_fd 5` 崩溃）、登录后不自动 SCSI 扫描、kind 节点 `/dev` 为独立 tmpfs（宿主新 sdX 节点不可见）、`/sys` 为 ro。解决：`177-setup-wsl-iscsi-hybrid.sh` 启动宿主 init netns 的全局 iscsid + 其他节点 `Name=iscsid` 占位进程（`/usr/local/bin/iscsid`，/run 为 noexec）、宿主添加 3 个 PodCIDR 路由、`wsl-iscsi-watcher.sh` 自动扫描 `/sys/class/scsi_host/host*/scan`、把宿主 `/sys/class/block/sd*` mknod 到各节点并每 15s 巡检 remount `/sys` rw；systemd 单元 `car-monit-wsl-iscsi-hybrid.service` 已 enabled。`175/176` 自动调用 177，可重复执行。
- **阶段 1 验收**：`176-verify-longhorn-pvc.sh` PASS（worker 写 → 删 Pod → worker2 读，校验和一致，replica=1）。
- **阶段 2 迁移**：`178-migrate-pvc-to-longhorn.sh`（旧 PV Retain → 删旧 PVC → 同名 Longhorn PVC → 源节点 hostPath helper Pod tar 复制 → diff 校验 → 删 lost+found）。已完成 ES（`data-es-ha-0/1/2`，3 节点打散、green、删 es-ha-1 恢复）、Kafka（`data-kafka-ha-0/1/2`，3 节点、3 voters、ISR=1,2,3、删 leader `kafka-ha-2` 恢复、临时 topic 读写）、Lakehouse `rustfs-data`（7 Pod 跨 3 节点）。CDC 2 Pod 跨节点。批次脚本 `179-car-monit-batch.sh`（已装 `/usr/local/bin/car-monit-batch.sh`）：`batch-es|batch-kafka|batch-flink|batch-data|restore-core|status`；当前按 12GB 内存约束运行核心集 + 批次 D（ES/Kafka/Flink 缩放 0）。
- **资源修正**：`180-apply-resource-recommendations.sh` 已应用并同步 k8s 清单（ES 768/1200、Kafka 448/768、Redis 32/128、Flink JM 384/512、TM 512/512、API 384/512、Backend 448/768、CDC 128/256、Search-sync 384/512、Front 32/64、Lakehouse 256/512）。**CNPG 例外**：`shared_buffers=512MB` 要求 request≥512Mi，采用 512Mi/1024Mi（手册 256/512 被 operator 拒绝）；CNPG 3/3 Healthy。
- **未完成/残留**：Flink JM/TM 跨节点需 RWX 或 S3，Longhorn RWX 在当前环境 CSI NFS NodeStage 超时（测试已清理），待阶段 4 RustFS S3；Redis Cluster 6 PVC、CNPG 3 PVC、flink-ha-data、备份/legacy PVC 仍为 local-path；未设置 ResourceQuota（全量 requests 约 10.2Gi > 手册 8Gi，按需批次下会阻塞）。WSL 重启后 systemd 自动执行 177，仍需按 6.3 清理 Unknown Pod/修复 Redis。

## 6.6 小核心常驻形态与 Redis/CNPG 迁移 Longhorn（2027-01-02，详见 HA-OPTIMIZATION-SMALL-RUNTIME-REPORT.md）

- **运行形态**：Redis Cluster 6 + CNPG 1（`shared_buffers=128MB`，256Mi/512Mi，Longhorn 存储）+ API/Backend/Front 1 + Kafka 1 + Flink JM/TM 各 1 + Lakehouse(api/iceberg-rest/ingest=1, rustfs=1)；ES/CDC/Search-sync=0。切换：`/usr/local/bin/car-monit-batch.sh batch-small`；恢复 HA：`restore-ha`（CNPG 3 实例同步复制、Kafka 3、Flink 2/2、Lakehouse 2）。
- **Redis Cluster → Longhorn**：`182-migrate-redis-longhorn.sh`（临时缩 API/Backend + sts 0 → `178` 逐 PVC 迁移 → sts 模板改 longhorn → 扩回 6 → `136` 修复 meet → 恢复）。6/6 `cluster_state:ok`，Pod 2/2/2 跨 3 节点。
- **CNPG → Longhorn（重要教训）**：**严禁直接删除/更换 CNPG PVC**（即使暂停 operator 并补全标签/ownerRef），CNPG 会进入 unrecoverable 并拒绝重建主实例（上游 issue #9423 同类问题）。正确做法：`184-rebuild-cnpg-longhorn.sh`（删 Cluster → apply 新清单（1 实例/Longhorn/128MB）→ 从 `car-monit-pg-backup` 最新 dump `pg_restore` 恢复 → 重启 API/Backend）。当前 `traffic` 库恢复自 2027-01-02 02:30 备份。
- **ResourceQuota**：`car-monit-quota` requests.memory=8Gi / limits.memory=12Gi / PVC≤40（当前用量 2656Mi/4416Mi/22）。脚本 `185-apply-resource-quota.sh`。
- **终检**：`bash runtime-logs/wsl-kind-cilium/186-verify-small-runtime.sh` → `RESULT: PASS`（副本数、Redis ok、CNPG healthy/128MB/longhorn、Gateway 三入口 200、配额、节点内存 ~25%）。
- **仍未完成**：`flink-ha-data` 共享 RWO PVC 迁移（需 RWX/S3，阶段 4）、备份 PVC 迁移、legacy 未使用 PVC（`car-monit-es-data`、`car-monit-kafka-data`、`pg18-data`、`redis-data`、`redis-ha-*`）清理确认、Longhorn 副本数仍为 1。

## 6.7 证据目录、备份 PVC 迁移与残留清理（2027-01-02）

- **证据目录**：`runtime-logs/wsl-kind-cilium/evidence/`，由 `187-capture-evidence.sh` 生成最新一次集群运行态快照（节点/Pod/PDB/PVC/配额/Longhorn 卷与副本/Redis 分片/CNPG 参数与库检查/Flink 作业/Gateway HTTP+HTTPS/etcd snapshot save+status）。文件头含采集时间；重跑脚本即刷新为最新快照（历史版本看 git log）。etcd 证据只记录 status 表（size/revision），不提交 .db 大文件。
- **备份 PVC 迁移**：`car-monit-pg-backup`、`redis-backup` 已迁 Longhorn（`178`；pg-backup 因配额拦截中断过一次，已补拷贝并 diff 校验通过；`178` helper Pod 现已内置 32Mi/128Mi 资源声明）。清单 `22-redis-backup.yaml`、`65-pg-backup.yaml` 的 PVC 已同步改 longhorn。
- **残留清理**：`188-cleanup-legacy-pv.sh` 已删除 6 个 legacy PVC（`car-monit-es-data/kafka-data/pg18-data/redis-data/data-redis-ha-0/1`）、全部迁移遗留的 Released 旧 local-path PV 及其节点数据目录；Longhorn 无孤儿卷（失败迁移卷已随 PVC 自动删除）。磁盘 134G→132G。
- **决策记录（单机模式 vs 高可用清单+1 实例）**：生产符合度上**保留 HA 清单、只缩副本**（degraded HA）优于单机模式——同一份 manifests/服务发现/备份恢复路径/PDB/运维脚本，升级与回滚路径一致，恢复 HA 只需 scale（`179 restore-ha`）；单机模式仅适合功能冒烟。注意：quorum 组件（Kafka KRaft、Redis Cluster、CNPG 同步复制）在 1 实例时无真正容错，CNPG 单实例必须移除 `postgresql.synchronous`，恢复 HA 时加回。

## 6.8 WSL 磁盘垃圾回收与控制面 etcd 备份自动化（2027-01-02）

- **磁盘垃圾回收**（`189-wsl-disk-gc.sh`，证据 `evidence/docker-gc.txt`）：删除 14 个废弃容器（k3d-v3 全套、mongo-rv、sys-edge-*、user-nginx、front-new-nginx-ha*、gauss3.0、3 个一次性容器）→ 清理未使用镜像/构建缓存/网络/匿名卷 → `dnf clean all`、journal 收缩到 200M、/tmp 与 `/srv/car-monit/logs` 过期清理。**根分区 132G→119G（释放约 13G）**。基线栈（kafka4.4/es9/cmt-pg18/og7/mysql8.0/redis-single/cmt-mosquitto/mysql97）与 kind/registry 运行容器保留。可选：如需回收 Windows 侧 vhdx，需 `wsl --shutdown` 后对 `%LOCALAPPDATA%\wsl\...ext4.vhdx` 执行 `Optimize-VHD`（会停集群，谨慎）。
- **控制面 DR（etcd 快照自动化）**：kind 单控制面无法在线增加 etcd 成员，控制面"高可用"落地为**数据面 DR 保护**：
  - `/usr/local/bin/car-monit-etcd-backup.sh`：etcd Pod 内 `snapshot save` → 经节点容器导出 `/srv/car-monit/etcd-backups/etcd-snap-<STAMP>.db`（首备 44M）+ `.status` + `.sha256`，保留最近 7 份；
  - systemd `car-monit-etcd-backup.timer`（每日 03:00，Persistent，已 enable）；
  - 恢复手册 `191-etcd-restore-runbook.sh`（只打印步骤：停 apiserver 静态 Pod → 清空 member → `etcdutl snapshot restore` → 恢复静态 Pod → 校验），**手册不自动执行**；
  - 证据：`evidence/etcd-backup.txt`（备份清单 + 最新 status）。
- **控制面真 HA**：需 3 Server 的 K3s 生产阶段（kind 无法在线加控制面节点）；本阶段以 etcd 快照备份 + 恢复手册作为 DR 底线。
- **仍未完成**：`flink-ha-data` 共享 PVC（RWX/S3，阶段 4）、Longhorn `defaultReplicaCount=1`、Longhorn Backup/监控告警（monitoring 缩 0）。

## 6.9 Kind 3master + 3worker 高可用部署方案（2027-01-03）

- **产物**：`kind-config-ha.yaml`（3 control-plane + 3 worker，禁用默认 CNI/kube-proxy，Cilium 1.20.6 接管；podSubnet 10.42.0.0/16、serviceSubnet 10.43.0.0/16，30080/30443 映射至首控制面）、`192-export-cluster-data.sh`（重建前导出 PG 37M custom dump + globals + Redis 6 RDB/nodes.conf + Kafka/ES 清单 + live YAML 到 `/srv/car-monit/migrate/latest`，**已实机执行成功**）、`193-redeploy-kind-ha.sh`（重建流水线，默认 dry-run，`EXECUTE=1` 才删除旧集群）。
- **已参数化 CLUSTER_NAME 的脚本**：`175-install-longhorn.sh`、`177-setup-wsl-iscsi-hybrid.sh`、`144-kafka-mode.sh`、`car-monit-etcd-backup.sh`、`179/186/190/193` 均支持 `CTX`/`CLUSTER_NAME` 环境变量，可服务 `cilium-lab` 或 `cilium-ha`。
- **为什么未在当前会话执行重建**：当前 `cilium-lab` 承载全部已验收数据与组件，12GB 内存下 6 节点 + 业务常驻内存吃紧（`193` dry-run 提示 available>=2600Mi），且 `193` 含删除旧集群的破坏性步骤；方案已完成配置、导出、脚本语法与 dry-run 验证，执行需维护窗口。执行命令：`EXECUTE=1 bash 193-redeploy-kind-ha.sh`。
- **实测回写进流水线的 4 个坑**：
  1. `ResourceQuota` 会连 `initContainer`（pvc-chown 等）一起统计，未声明资源会被拒 → 必须先建 `LimitRange` 默认值（`194`）；
  2. `traffic` dump 不含 `iceberg` 库/角色 → 需按 `lakehouse-catalog-db` Secret（键 `username`/`password`）重建 iceberg 角色与库，否则 `iceberg-rest` 报密码认证失败；
  3. Kafka 3-voter KRaft StatefulSet 不能直接缩到 1（UnknownHostException kafka-ha-1/2 崩溃）→ 单副本必须用独立单 voter 部署 `22-kafka.yaml`（`144-kafka-mode.sh single`，本机已实机落地 `car-monit-kafka` 1/1 Running）；
  4. WSL 重启后 Longhorn 变通层需重跑 177、清 Unknown Pod、Redis meet 修复（`195-recover-post-restart.sh`）。
- **当前运行形态（`186` RESULT: PASS）**：Redis 6 + CNPG 1(128MB/Longhorn) + Kafka 单节点(`car-monit-kafka` 1) + Flink JM/TM 各 1 + Lakehouse 1×4 + API/Backend/Front 1；ES/CDC/Search-sync 0；Gateway 200；内存 7.4G/12G。

## 6.10 Flink HA/checkpoint 迁 RustFS S3（v2.0 阶段 4，2027-01-02 已实施）

- **背景**：Flink 2.2.1 fat jar（`car-monit/flink-tools:kind-ha`）不含 S3 filesystem/AWS SDK，原 `flink-ha-data`(local-path RWO) + `nodeSelector: cilium-lab-worker` 使 JM/TM 无法跨节点打散；Longhorn RWX 在本 WSL 环境 CSI NFS NodeStage 超时不可用。改用 RustFS S3 共享 HA 元数据与 checkpoint。
- **实测前置**：RustFS S3 endpoint `http://rustfs.lakehouse.svc.cluster.local:9000`（path-style、AK/SK 从 `lakehouse/lakehouse-s3`），经 SigV4 验证创建 `flink-ha` bucket 并读写通过；Maven Central `flink-s3-fs-hadoop-2.2.1.jar`（31M，含 `META-INF/services/org.apache.flink.core.fs.FileSystemFactory` → `S3FileSystemFactory`）可下载。
- **落地方式**（脚本 `196-migrate-flink-to-rustfs-s3.sh`，清单 `k8s/40a-flink-ha.yaml` 已同步）：
  1. S3 插件 jar 分发到 3 节点 `/opt/flink-s3/`，经 hostPath `/s3-plugin` 挂载，启动脚本 `-cp` 追加该 jar（Flink fat jar 通过 SPI 识别 `s3://`；不重建镜像）；
  2. `flink-ha-config`：`high-availability.storageDir=s3://flink-ha/ha`、`state.checkpoints.directory=s3://flink-ha/checkpoints`、`state.savepoints.directory=s3://flink-ha/savepoints`，新增 `s3.endpoint` / `s3.path-style-access: true`；
  3. 同步 `lakehouse-s3` → `car-monit/flink-s3` Secret，JM/TM 注入 `AWS_ACCESS_KEY_ID`/`AWS_SECRET_ACCESS_KEY`/`AWS_REGION=us-east-1`；
  4. 移除 JM/TM `nodeSelector` 与 `flink-ha-data` 挂载，恢复 JM/TM 各 2 副本。
- **验收证据**：JM 日志 `FlinkS3FileSystem - Created Flink S3 FS`、`FileSystemJobResultStore - Created highly available job result storage directory at s3://flink-ha/ha/job-result-store/car-monit-flink`；S3 `LIST /flink-ha` 含 `ha/job-result-store/car-monit-flink/`；JM/TM 2+2 分布 worker/worker2/control-plane 跨 3 节点，PDB ALLOWED=1。
- **注意**：Kafka 单节点形态仍用 `144-kafka-mode.sh single`；Flink 恢复 HA 全量仍走 `179 restore-ha`（ES/CDC/Search-sync 批次不变）。

## 7. 磁盘清理（D 盘空间回收）

```bash
# WSL 内：删除构建暂存（jar 已烘焙进镜像；carmonit 备份先移到 /srv 保留）
sudo mkdir -p /srv/car-monit/kind && mv /home/dev/kind-build/pg/carmonit.sql.gz /srv/car-monit/kind/ 2>/dev/null || true
rm -rf /home/dev/kind-build
# Docker：删除已被 Jib 取代的旧镜像与悬空层
docker rmi car-monit/api:kind-80ecb43b car-monit/backend:kind-07fc087a eclipse-temurin:21-jre-jammy 2>/dev/null
docker rmi ghcr.io/k3d-io/k3d-tools:5.9.0 ghcr.io/k3d-io/k3d-proxy:5.9.0 rancher/k3s:v1.35.5-k3s1 2>/dev/null  # 旧 k3d 遗留
docker image prune -f          # 悬空镜像
# Kind 节点内未使用镜像（旧 api:kind-* 等）
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do docker exec $n crictl rmi --prune; done
```

WSL 文件删除后 `ext4.vhdx` 不会自动收缩，需要停机压缩：

```powershell
wsl --shutdown
# 方式一（Hyper-V 模块可用时）：
Optimize-VHD -Path D:\wsl\openEuler-24.03-LTS-SP4\ext4.vhdx -Mode Full
# 方式二（无 Optimize-VHD）：
# diskpart → select vdisk file="D:\wsl\openEuler-24.03-LTS-SP4\ext4.vhdx" → attach vdisk readonly → compact vdisk → detach vdisk → exit
wsl -d openEuler-24.03-LTS-SP4 -- bash -c "systemctl is-active docker kind-node-ips"
```

重启后集群自动恢复（节点 `unless-stopped` + IP 固定服务），PG/Redis/Kafka PVC 数据保留；ES 若重启后索引为空，按第 3 节重建。

## 8. CNCF 组件（ArgoCD/Kyverno/Prometheus/Loki/OTel/KEDA）

- 全部恢复运行；临时腾内存可用脚本 `41-scale-down-cncf.sh`（记录原副本数），恢复用 `51-restore-cncf.sh`。
- car-monit 命名空间未被 Prometheus ServiceMonitor 覆盖，容器级指标经 cAdvisor 自动采集，可在 Grafana 按 namespace=pod 过滤查看。

## 9. 故障排查速查

| 现象 | 排查 |
| :--- | :--- |
| 大量 Pod `Unknown` / Pod 卡 `ContainerCreating` | WSL 曾异常重启且节点 IP 漂移 → 核对 cp IP=172.19.0.4（`docker inspect`），必要时跑 `59b-fix-cp-ip2.sh`，再删除卡死 Pod（`57b-delete-stuck-all.sh`） |
| backend CrashLoop | 看 `LOG_PATH` 是否存在（应为 /tmp）、PG/Redis Service DNS |
| `/captchaImage` 500 Fontconfig | 镜像缺字体（java21-slim 已内置 fontconfig+ttf-dejavu；勿换回无字体 base） |
| ES 文档数与 PG 不一致 | Outbox pending（`status=0`）说明 relay 未跑；ES 空则按第 3 节重建索引 |
| api `/base/**` 外部无 token 返回 200 | env `TRAFFIC_AUTH_ENABLED=false`（本机设计），内部 `/api/v1/internal/**` 仍强制 X-Internal-Token |
| CNPG 实例卡 `Init:Pulling` | 节点缺 `ghcr.io/cloudnative-pg/postgresql:18-bookworm`：宿主经 `ghcr.m.daocloud.io` 拉取后 `kind load docker-image` 到三节点，再删卡住 Pod（脚本 `75n/75o`） |
| CNPG PVC Pending | local-path helper 镜像被 `crictl rmi --prune` 清除且节点拉不到 docker.io：`kubectl -n local-path-storage get cm local-path-config -o jsonpath='{.data.helperPod\.yaml}'` 确认镜像为 `alpine:3.20`（脚本 `75h`） |
| 应用连 PG 报 `28P01 password authentication failed for user "postgres"` / `User "postgres" has no password assigned` | CNPG 1.31 默认关闭 superuser 远程访问；清单必须 `enableSuperuserAccess: true`，核对 `kubectl -n car-monit get cluster car-monit-pg-ha -o jsonpath='{.spec.enableSuperuserAccess}'`（脚本 `88`） |
| CNPG 集群 healthy 但应用 `-app` secret 用户不对 | `bootstrap.initdb.owner` 必须为非超级用户（本清单 `app`），否则 `-app` Secret 指向 postgres 且无角色对应 |
| WSL CPU 飙高 / 风扇响 | 先查宿主遗留服务重启：`systemctl show car-monit-backend car-monit-api -p NRestarts -p ActiveState`（应为 disabled/inactive）；再查 `car-monit-pf` 是否空转与 `/tmp/car-monit-pf.log`；最后 `top`/`docker stats` 看 kind 节点（见 6.1） |
| 登录返回“系统异常，请联系管理员” | 旧镜像（`jib-07fc087a` 前）会把业务异常吞成通用文案；确认 backend 镜像为 `jib-656be1f3`（`kubectl -n car-monit get deploy car-monit-backend -o jsonpath='{.spec.template.spec.containers[0].image}'`），若仍出现查 backend 日志 `发生未知异常` 堆栈 |
| 应用报 Redis 连接失败 / 一直读到旧数据 | 先看模式：`kubectl -n car-monit get cm redis-client-config -o yaml`；Cluster 模式检查 `CLUSTER INFO` 的 `cluster_state:ok`/`cluster_slots_ok:16384` 与 `SPRING_DATA_REDIS_PASSWORD` 是否正确；单节点模式检查 `deploy/car-monit-redis` 是否 Ready 与 secret `redis-client-auth`；Sentinel 已停用（过渡方案） |
| Cluster 模式 `CLUSTERDOWN` / 节点 `cluster_slots_ok` 只有自己那部分 | 通常是 redis-cluster 曾缩 0 后恢复、Pod IP 变化但 PVC `nodes.conf` 仍是旧 IP；执行 `bash runtime-logs/wsl-kind-cilium/136-repair-cluster-meet.sh` 做全互为 `CLUSTER MEET` 刷新地址，秒级恢复 |
