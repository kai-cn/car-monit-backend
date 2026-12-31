<!--
@description car-monit api/backend 部署到 WSL2 + Kind + Cilium 集群的方案与实测记录
@author Tencent Hunyuan Hy
@date 2027-01-01 02:58:00
@usage 按“构建 → 加载镜像 → 创建 Secret → 应用清单 → 验收”顺序执行
@dependencies 已按 docs/在 WSL2 + Kind 上搭建 Cilium 集群并分步部署 CNCF 组件.md 建好 cilium-lab 集群
-->

# car-monit api/backend 在 Kind 集群中的部署方案

> **2027-01-01 更新**：全栈服务（PG18 opt3/Redis/Kafka/ES/front/api/backend/Flink job/OutboxRelay/SearchSync/模拟器）已全部迁移进 Kind 并完成 opt3 1 万轨迹全链路实测，见同目录 `../OPT3-FULLCHAIN-KIND.md` 与最终清单 `20-pg.yaml`~`43-simulator-job.yaml`、脚本 `37`~`51`；本文档保留为最初中间件复用宿主方案（已被上者取代）。

## 1. 目标与架构

- 集群：`kind-cilium-lab`（Cilium 1.20.6，kubeProxyReplacement=true），命名空间 `car-monit`。
- 工作负载（均单副本 Deployment + ClusterIP Service）：
  - `car-monit-api`：镜像 `car-monit/api:kind-80ecb43b`（Spring Boot 4.1.2 / JDK 21，源码 `car-monit-api` 分支 `docs/unified-lakehouse-v1` HEAD `80ecb43b`），端口 `9902`。
  - `car-monit-backend`：镜像 `car-monit/backend:kind-07fc087a`（Spring Boot 4.1.2 / JDK 21，源码 `car-monit-backend` master `07fc087a`），端口 `9989`。
- 依赖中间件继续复用 WSL 宿主上已在运行的容器（`network_mode=host`，绑定 `0.0.0.0`）：
  - PostgreSQL 18（容器 `cmt-pg18`）：`172.19.0.1:5433`，库 `traffic`，schema `jl_data01`（api）/ `carmonit`（backend）。
  - Redis（容器 `redis-single`）：`172.19.0.1:6379`。
  - `es9` / `kafka4.4` 当前为节省内存停止；pods 内通过环境变量 `ELASTICSEARCH_HOST=172.19.0.1`、`SPRING_KAFKA_BOOTSTRAP_SERVERS=172.19.0.1:9092` 预留地址，api 默认 `traffic.query.engine=legacy`、`traffic.sync.enabled=false`，不依赖 ES/Kafka 即可启动并服务 `/base/**` 查询。
- 网络路径：`kind` Docker 网络子网 `172.19.0.0/16`，网关 `172.19.0.1`；已实测 Pod 内可 TCP 连通 `172.19.0.1:5433` 与 `172.19.0.1:6379`。
- 服务互调（替代原 systemd 的 `127.0.0.1` 写法）：
  - api → backend：`SYSBASE_URL=http://car-monit-backend:9989`
  - backend → api：`VEHICLE_MONITOR_BASE_URL=http://car-monit-api:9902`
  - 已实测 Pod 内经 Cilium ClusterIP/DNS 双向 HTTP 返回 200。
- 配置注入：`/srv/env/wsl-prod.env`（权限 600）不入仓库；部署脚本用 `kubectl create secret generic car-monit-env --from-env-file=...` 生成 Secret，Deployment 用 `envFrom` 引用，再用显式 `env` 覆盖集群内地址。镜像内不烘焙任何密钥。

## 2. 构建与加载流程

1. 拉取最新源码：
   - api：`git -C D:\work\IdeaProjects\car-monit-api pull --ff-only origin docs/unified-lakehouse-v1`（已更新到 `80ecb43b`）。
   - backend：本地 master `07fc087a`（已推送）。
2. `24-build-app-jars.sh`：rsync 必要模块到 WSL ext4 暂存目录（`/home/dev/kind-build`），用 `JAVA_HOME=/usr/lib/jvm/java-21 mvn -B -ntp -DskipTests package` 重新打包：
   - `pro-business-api-1.0.jar`（约 106M）
   - `ruoyi-admin.jar`（约 111M）
3. `25-build-app-images.sh`：基于 `eclipse-temurin:21-jre-jammy` 构建运行镜像（非 root 用户 `carmonit`，仅 jar + JVM 参数），然后 `kind load docker-image` 导入 3 个节点。因 Kind 节点内 containerd 对 docker.io 拉取受限，必须走“宿主 docker 构建 + kind load”路径。
4. `26-deploy-apps.sh`：创建/更新 Secret → 应用清单 → 等待 rollout → 端口转发冒烟。

```bash
bash runtime-logs/wsl-kind-cilium/24-build-app-jars.sh
bash runtime-logs/wsl-kind-cilium/25-build-app-images.sh
bash runtime-logs/wsl-kind-cilium/26-deploy-apps.sh
bash runtime-logs/wsl-kind-cilium/28-verify-apps.sh   # 验收并产出 apps-report.txt
```

## 3. 关键容器配置

| 项 | api | backend |
| :--- | :--- | :--- |
| 端口 | 9902 | 9989 |
| JVM | `-Xms256m -Xmx768m --add-opens=java.base/java.lang=ALL-UNNAMED` | 同左 |
| DB | `SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_URL` → `jdbc:postgresql://172.19.0.1:5433/traffic?currentSchema=jl_data01...` | `SPRING_DATASOURCE_DRUID_MASTER_URL` → `jdbc:postgresql://172.19.0.1:5433/traffic?currentSchema=carmonit...` |
| Redis | `SPRING_DATA_REDIS_HOST=172.19.0.1`、`SPRING_DATA_REDIS_PORT=6379` | `REDIS_HOST=172.19.0.1`、`REDIS_PORT=6379` |
| 互调地址 | `SYSBASE_URL=http://car-monit-backend:9989` | `VEHICLE_MONITOR_BASE_URL=http://car-monit-api:9902` |
| 日志目录 | `-DLOG_HOME=/app/logs` | `LOG_PATH=/app/logs`（logback.xml 默认 `/home/ruoyi/logs`，容器内不存在会导致启动失败） |
| Secret | `car-monit-env`（来自 `/srv/env/wsl-prod.env`） | 同左 |
| 资源 | requests 200m/512Mi，limits 1000m/1024Mi | 同左 |
| 探针 | tcpSocket:9902（startup 5s×36，readiness 5s×6，liveness 10s×6） | httpGet `/captchaImage`:9989（startup 5s×48，readiness 5s×6，liveness 15s×6） |

补充说明：
- 原 systemd 启动参数里的 `-Dsync.full-sync-enabled=false` 等旧开关在最新 api 代码中已无对应配置项（`traffic.sync.enabled` 默认即为 `false`），部署环境变量保留 `SYNC_FULL_SYNC_ENABLED=false` 作为兼容兜底。
- 未部署 MySQL：后端已改为直接连 Postgres（`carmonit` schema），api 的车牌字典改为读 `jl_data01.dim_plate_color`，均不再需要 MySQL 连接。

## 4. 实测结果（2027-01-01 01:18）

- `deployment.apps/car-monit-api 1/1`、`deployment.apps/car-monit-backend 1/1`，Pod 全部 Running/Ready。
- Service/Endpoints：`car-monit-api 10.43.66.172:9902 -> 10.42.2.33:9902`；`car-monit-backend 10.43.247.49:9989 -> 10.42.1.44:9989`。
- 跨服务：api Pod 调 `car-monit-backend:9989/captchaImage` → `HTTP/1.1 200`；backend Pod 调 `car-monit-api:9902/base/vehicleweight/list` → `HTTP/1.1 200`。
- 冒烟（port-forward）：
  - api `/base/vehicleweight/list` → `HTTP 200`，`{"total":5000,"code":200,"msg":"查询成功","rows":10...}`；
  - backend `/captchaImage` → `HTTP 200`（返回验证码图片 JSON）；`/getInfo` → `HTTP 200` + `code=401`（未登录鉴权行为）；
  - Windows 侧经 port-forward 访问以上两个端点均 `HTTP 200`（mirrored 模式下 WSL 端口的 Windows 可达性已复验）。
- 中间件连接：`pg_stat_activity` 可见 `carmonit-backend`（5 连接）与 PostgreSQL JDBC Driver（5 连接）；Redis `CLIENT LIST` 可见 Pod 来源（`172.19.0.2/172.19.0.3`）。
- 内存：api+backend 加入后 WSL `free -h` 约 `5.6Gi used / 11Gi`。
- 已知非阻断问题：api 启动后部分后台查询日志报 `PSQLException: ERROR: operator does not exist: character varying = smallint`（`OdsRtSzdnSnapshotFlowAddcodeMapper.selectOdsRtSzdnSnapshotFlowAddcodeListNew`，SQL 内 `opt2_code_map.code` 等字段类型与比较参数类型不匹配），来自业务 SQL 与当前库表结构差异，非部署配置问题；api 主查询端点正常响应。如需彻底消除，应在 api 代码/Mapper 中补显式类型转换（如 `::text`/`::smallint`）并复核库表类型（本次未改业务代码）。

## 5. 高可用与生产化注意事项（当前未启用）

- 当前 `replicas=1`：api/backend 均含定时任务/选主（`@LeaderOnly`）、雪花 worker_id 等约束，直接扩 2 副本前需按文档配置选主与 `CAR_MONIT_SNOWFLAKE_WORKER_ID`（建议 StatefulSet/序号注入），并确认共享 Redis 锁/导出任务状态一致。
- 中间件目前经 `172.19.0.1` 网关访问 WSL 宿主容器，属于开发环境折中；生产应改为集群内 StatefulSet（Postgres/Redis）或独立高可用中间件，并配合 NetworkPolicy 限制出口。
- Secret 由部署机临时注入；生产应改用 External Secrets / Sealed Secrets，并纳入轮换。
- 暴露方式目前用 `kubectl port-forward`；生产建议 Ingress/Gateway + TLS。
- 镜像 400MB 左右（基础 JRE 镜像 + 100M+ fat jar）；生产可改用分层/精简 JRE 或 jlink。

## 6. 回滚

```bash
kubectl --context kind-cilium-lab -n car-monit rollout undo deployment/car-monit-api
kubectl --context kind-cilium-lab -n car-monit rollout undo deployment/car-monit-backend
# 完整下线（确认后执行）：
kubectl --context kind-cilium-lab delete namespace car-monit
```
