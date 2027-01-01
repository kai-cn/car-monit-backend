<!--
@description car-monit Kind 集群 PostgreSQL 高可用落地与验收报告（CNPG operator v1.31.0 + 2 实例同步复制集群 + 应用切换 + 故障切换实测）
@author Tencent Hunyuan Hy
@date 2027-01-01 18:55:00
@usage 按“落地步骤（脚本 74/75/76/80/81/88/89）→ 验收结果 → 踩坑与修复 → 回滚”查阅
@dependencies kind 集群 cilium-lab、CNPG operator v1.31.0、镜像 ghcr.io/cloudnative-pg/postgresql:18-bookworm（已 kind load 至三节点）、/srv/env/wsl-prod.env
-->

# PG 高可用（CNPG）落地与验收报告

## 1. 目标与最终形态

- 目标：本地 Kind 集群上落地 PostgreSQL 高可用，替代原单实例 StatefulSet `car-monit-pg18`。
- 最终形态：
  - Operator：CloudNativePG `v1.31.0`（`cnpg-system` 命名空间，经 GitHub API 下载清单安装，脚本 `74b-fetch-cnpg.sh`）。
  - Cluster：`car-monit-pg-ha`（命名空间 `car-monit`，清单 `k8s/70-cnpg.yaml`），`instances: 2`，镜像 `ghcr.io/cloudnative-pg/postgresql:18-bookworm`（实际版本 18rc1）。
  - 复制：同步复制 `synchronous.method=any, number=1, dataDurability=preferred`；primary 侧 `synchronous_standby_names=ANY 1 ("car-monit-pg-ha-2")`、`synchronous_commit=on`，副本 `state=streaming sync=quorum`。
  - 存储：`standard`（local-path）8Gi × 2，PVC Bound。
  - 服务：`car-monit-pg-ha-rw`（当前 primary）、`car-monit-pg-ha-ro`（只读副本）、`car-monit-pg-ha-r`（全部实例，5432）。
  - 反亲和：`enablePodAntiAffinity=true / topologyKey=kubernetes.io/hostname / podAntiAffinityType=required`，两实例分布在不同 worker（`cilium-lab-worker`、`cilium-lab-worker2`）。
  - 超级用户访问：`enableSuperuserAccess: true`（**关键**，见第 4 节）。
  - 应用连接：backend、api、flink-job、flink-cdc、flink-search-sync、simulator 清单与备份 CronJob 全部改指 `car-monit-pg-ha-rw:5432`；`kubernetes.io/port-forward` 15432 改指 `svc/car-monit-pg-ha-rw 5432`。
  - 旧 `car-monit-pg18`：StatefulSet 缩至 0，PVC `car-monit-pg18-data` 保留用于回滚。

## 2. 落地步骤（脚本顺序）

| 步骤 | 脚本 | 说明 |
| :--- | :--- | :--- |
| 1 | `74-pg-ha.sh` | 旧库 `pg_dump -Fc` 到备份 PVC（`traffic-preha.dump`，37MB）、安装 CNPG operator、注入 superuser Secret、应用集群清单 |
| 2 | `75h-helper-alpine-fallback.sh` | local-path helper 镜像改 `alpine:3.20`（原 helper 镜像被 `crictl rmi --prune` 清除且节点无法直连 docker.io，导致 PVC Pending） |
| 3 | `75l/75m/75n-pull-pg-image.sh` | 定位实例卡在 `Init:Pulling`：节点缺 `ghcr.io/cloudnative-pg/postgresql:18-bookworm`；经 `ghcr.m.daocloud.io` 拉取后 `kind load docker-image` 到三节点 |
| 4 | `75o-recover-cnpg-pod.sh` | 删除卡在 Pulling 的 Pod，集群 5 轮内达到 healthy（2/2） |
| 5 | `76g-recreate-cnpg-appowner.sh` | 清单修正（移除 70-cnpg.yaml 内置占位 Secret，避免覆盖真实密码；`bootstrap.initdb.owner: app` 让 CNPG 创建 `app` 角色并同步 `-app` secret 密码；去掉与同步复制冲突的 `synchronous_commit: off`）后重建集群，42s healthy |
| 6 | `80-restore-dump-to-cnpg.sh` | Job 挂载备份 PVC 对 `car-monit-pg-ha-rw/traffic` 执行 `pg_restore --no-owner --no-privileges -j 2`，rc=0、errors=0、47s；恢复后 carmonit 89 / jl_data01 129 / ctl 8 表，库 159MB |
| 7 | `80b-compare-restore.sh` | 226 张表逐表比对旧 PG18 与 CNPG 行数：225 表完全一致，仅 `carmonit.sys_logininfor` 10 vs 8（dump 之后旧库新增 2 条登录日志）；关键表 `zdata_trail_fitting=20015`、`ods_szdn_gantry=1558`、`ods_szdn_toll=327`、`sys_user=8` |
| 8 | `81-switch-apps-to-pg-ha.sh` + `83/83b` | 应用清单改指 `-rw` 并滚动更新；修复一次性坑：apply 把副本数重置为 2 导致 worker2 缺镜像卡 Pulling，已缩回 1 副本并 `kind load` 全部 `car-monit/*` 镜像到三节点 |
| 9 | `83c/83d` | 端口转发脚本 15432 目标改 `svc/car-monit-pg-ha-rw 5432`，重启 systemd 服务并确认 4 个监听 |
| 10 | `84-verify-post-switch.sh` | 切换后功能验收 8/8 通过 |
| 11 | `85-failover-test.sh` + `85b/85c/86/87` | 两轮故障切换实测与口令陷阱定位（见下） |
| 12 | `88-enable-superuser-access.sh` | 清单加 `enableSuperuserAccess: true`，operator 立即同步 postgres 口令，应用恢复 |
| 13 | `89-retire-old-pg18-and-test-backup.sh` | 故障切换后二次验收 7/7 通过；旧 PG18 缩 0；备份 CronJob 实测产出 `traffic-20270101-050605.dump`（37MB） |

## 3. 验收结果

### 3.1 切换后功能验收（`84-verify-post-switch.sh`，pass=8 fail=0）

- backend：`/captchaImage` + `/login` 200、`/base/fitting/list` 200（total=20015）、`/base/snapshotflow/list` 200（total=87206）。
- api：内部 `/api/v1/internal/base/feerecords/list` 200（total=77668）、fitting list 200（total=20015）。
- front：`/` 200（6671 bytes）、`/prod-api/getInfo` 200。
- Windows 经端口转发访问：`localhost:18080` 200、`/prod-api/captchaImage` 200。
- 主机 15432 直连 CNPG：`tcp_15432_role=primary server=18rc1`。
- 应用错误日志：api/backend/flink-search-sync 0；flink-cdc 2 条为 Kafka telemetry 不支持版本的无害 DEBUG（`UnsupportedVersionException: GET_TELEMETRY_SUBSCRIPTIONS`）。

### 3.2 故障切换验收（开启 `enableSuperuserAccess` 后，`85-failover-test.sh`，pass=7 fail=0）

- 强杀主实例 Pod（`--force --grace-period=0`）：17s 内选举新主（`-1` → `-2`），`-rw` 端点切到新主，旧主 16s 后以副本重新加入。
- 新主复制状态：`replica=car-monit-pg-ha-1 state=streaming sync=quorum`，`synchronous_standby_names=ANY 1 ("car-monit-pg-ha-1")`，`synchronous_commit=on`。
- 数据完整性：`jl_data01.zdata_trail_fitting` 切换前后均 20015；经 `-rw` 服务以 app 用户写入成功。
- 应用恢复：backend 登录 + 查询（attempts=1，一次成功）、api 内部拟合列表、front 首页均通过；连接表显示 api/backend/flink-cdc 均重新连到新主。

## 4. 踩坑与修复（重要）

1. **CNPG v1.31 默认关闭超级用户远程访问**：不设 `enableSuperuserAccess: true` 时，实例控制器 `reconcileSuperuserPassword` 走 `DisableSuperuserPassword`（`ALTER ROLE postgres WITH PASSWORD NULL`），初始化后 `postgres` 角色无口令、主机连接报 `28P01`（`User "postgres" has no password assigned`）；手工 `ALTER ROLE` 在 failover 切主后会被新主再次置空。修复：清单加 `enableSuperuserAccess: true`，operator 会按 `superuserSecret` 在初始化/切主后持续同步口令（来源：CNPG 源码 `internal/management/controller/instance_controller.go` `reconcileSuperuserPassword` + `pkg/management/postgres/utils/roles.go` `DisableSuperuserPassword`）。
2. **`bootstrap.initdb.owner` 需为普通角色**：默认 `postgres` 时 CNPG 生成的 `-app` Secret 无人使用（username 也是 postgres）；改 `owner: app` 后 `app` 角色获得 `-app` secret 密码，`traffic` 库归 app 所有，应用（postgres 超级用户）与只读服务（app）均正常。
3. **`synchronous_commit: off` 与同步复制冲突**：手动设 off 会让提交不等待同步副本；已移除，交由 CNPG 托管为 `on`。
4. **local-path helper 镜像**：`crictl rmi --prune` 清掉 helper 镜像后节点拉不到 `docker.io/kindest/local-path-helper` 致 PVC Pending；改为本地已有 `alpine:3.20`（`/bin/sh` 可执行 helper 脚本）后恢复。
5. **节点缺 CNPG PG 镜像**：`ghcr.io` 在节点不可达导致 `bootstrap-instance` 卡 `Pulling`；在宿主经 `ghcr.m.daocloud.io/cloudnative-pg/postgresql:18-bookworm` 拉取并 `kind load docker-image` 到三节点。
6. **清单内置占位 Secret**：`70-cnpg.yaml` 曾包含占位密码 Secret，重新 apply 会覆盖真实 Secret（占位串 18 字符）；已从清单移除 Secret 资源，由脚本从 `/srv/env/wsl-prod.env` 注入。
7. **应用清单 apply 重置副本数**：10-api/11-backend 清单为 replicas: 2，直接 apply 会导致调度到 worker2 缺镜像卡 Pulling；脚本改为应用时降为 1 副本（WSL 11Gi 内存约束），并先 `kind load` 全部应用镜像。
8. **flink-cdc 无重连**：`OutboxRelay` 启动时一次性 `DriverManager.getConnection`，DB 口令错误期间启动即崩并在 CrashLoopBackOff 中反复失败；口令修复后 `rollout restart` 即恢复（`Outbox relay(opt2) 已启动`）。

## 5. 回滚路径

- 应用回滚到旧单实例 PG18：
  1. `kubectl --context kind-cilium-lab -n car-monit scale statefulset car-monit-pg18 --replicas=1` 等待 Ready；
  2. 将 `k8s/10-api.yaml`、`11-backend.yaml`、`40/41/42/43`、`65-pg-backup.yaml` 中 `car-monit-pg-ha-rw:5432` 改回 `car-monit-pg18:5433`（备份 Secret 改回 `car-monit-pg-auth/POSTGRES_PASSWORD`）并 apply；
  3. 端口转发 15432 改回 `svc/car-monit-pg18 5433`。
- 注意：切换后旧 PG18 的数据停留在切换时刻（dump 之后仅新增少量 `sys_logininfor` 登录日志），回滚会丢失切换后的写入。
