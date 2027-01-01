<!--
@description car-monit Kind 集群运维命令手册（Windows 访问入口 / PG 连接 / 日常运维 / 备份恢复 / 造数验证 / 清理与 WSL 磁盘回收）
@author Tencent Hunyuan Hy
@date 2027-01-01 08:45:00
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

### 1.2 Windows 直连 PG18（库 traffic，schema jl_data01/carmonit/ctl）

```powershell
# 端口转发（任一 Windows 终端保持运行）
wsl -d openEuler-24.03-LTS-SP4 -- kubectl --context kind-cilium-lab -n car-monit port-forward svc/car-monit-pg18 15432:5433
```

- 连接参数：`host=127.0.0.1  port=15432  db=traffic  user=postgres`
- 密码：取 `/srv/env/wsl-prod.env` 中 `SPRING_DATASOURCE_DRUID_MASTER_PASSWORD`（与集群 `car-monit-pg-auth` Secret 同值）
- 客户端：DBeaver/pgAdmin/Navicat 任选；命令行可用 `wsl psql "postgresql://postgres:<密码>@127.0.0.1:15432/traffic"`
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

# 进 PG 执行 SQL
kubectl --context $CTX -n car-monit exec -it car-monit-pg18-0 -- psql -U postgres -d traffic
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
gunzip < cat 备份.sql 或 pg_restore -h car-monit-pg18 -p 5433 -U postgres -d traffic --clean --if-exists /backup/traffic-xxx.dump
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
- **PDB**：api/backend/front `minAvailable=1`；PG 单实例 `maxUnavailable=0`（排空前必须人工 `kubectl drain --ignore-daemonsets --delete-emptydir-data` 前先删 PDB 或手动迁移）。
- **持久化**：PG(Kafka) PVC=local-path；ES/Redis 已由 emptyDir 改为 PVC（ES 5Gi、Redis 2Gi AOF）。
- **备份**：PG 每日 `pg_dump -Fc` → 独立 PVC，保留 7 天。
- **安全加固**：api/backend/front/备份 Job `automountServiceAccountToken: false`。
- **单节点资源限制下的明确边界**：PG/Kafka/ES/Redis 均为单实例（WSL 12GB/6vCPU 无法承载多副本仲裁），真正的数据库/消息高可用需迁移到独立主机或云托管；本配置目标是**故障自动恢复 + 数据持久 + 快速重建**。
- PG18 已带生产参数：`wal_level=logical、shared_buffers=512MB、max_wal_senders=10、pg_stat_statements` 等。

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
