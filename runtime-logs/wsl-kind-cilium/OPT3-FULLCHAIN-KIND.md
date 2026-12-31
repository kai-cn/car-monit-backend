<!--
@description car-monit 全栈服务从 WSL systemd/docker-compose 迁移到 Kind 集群的部署方案、api opt3 提交梳理与 1 万轨迹全链路实测报告
@author Tencent Hunyuan Hy
@date 2027-01-01 06:40:00
@usage 先按阶段完成镜像构建与 kind load，再执行 43/47/48/50 脚本复现部署与 1 万轨迹全链路验收
@dependencies kind 集群 cilium-lab（Cilium 1.20.6）、WSL JDK21/Maven、/srv/env/wsl-prod.env（Secret 来源，不入库）
-->

# car-monit 全栈 Kind 化部署与 opt3 1 万轨迹全链路实测

## 1. 迁移范围（WSL 现有服务 → Kind）

原 WSL 运行方式全部停止（`systemctl stop car-monit-api car-monit-backend front-new-ha-vip-proxy`，`docker compose -p wsl-services stop`、`docker compose -p front-new-ha stop`，并额外 `docker stop cmt-pg18`），在 Kind 命名空间 `car-monit` 内重建：

| 原 WSL 服务 | Kind 内对象 | 镜像/端口 | 说明 |
| :--- | :--- | :--- | :--- |
| compose `wsl-services/pg18`（cmt-pg18，host 5433） | StatefulSet `car-monit-pg18` + PVC 8Gi + Svc 5433 | `car-monit/pg-opt3:kind`（多阶段，480MB） | 首次启动自动执行 opt3 schema/seed/indexes/comments + carmonit 管理库导入 |
| compose `wsl-services/redis`（redis-single） | Deployment `car-monit-redis` + Svc 6379 | `redis:8.2` | 128MB maxmemory，缓存语义无持久化 |
| compose `wsl-services/kafka`（kafka4.4） | Deployment `car-monit-kafka` + PVC 5Gi + Svc 9092/9093 | `apache/kafka:4.4.0` | KRaft 单节点，quorum voter 用 `127.0.0.1:9093`（避免 Pod 未就绪时 Service 无 Endpoints） |
| compose `wsl-services/es`（es9） | Deployment `car-monit-es` + Svc 9200 | `elasticsearch:9.5.7` | single-node、关安全、512m 堆，emptyDir |
| compose `front-new-ha`（nginx-ha1/ha2 + keepalived） | Deployment `car-monit-front` replicas=2 + Svc 80 | `car-monit/front:kind`（多阶段，85.4MB） | K8s Service/Kube-probe 取代 keepalived VIP；`/prod-api/` 反代 `car-monit-backend:9989` |
| systemd `front-new-ha-vip-proxy` | 未单独部署 | — | 仅 Windows→WSL VIP 入口转发；Kind 下用 `kubectl port-forward svc/car-monit-front` 等效验证 |
| systemd `car-monit-api`（jar 9902） | Deployment `car-monit-api` + Svc 9902 | `car-monit/api:jib-80ecb43b`（Jib，208MB） | 源码 api `docs/unified-lakehouse-v1` HEAD `80ecb43b` |
| systemd `car-monit-backend`（jar 9989） | Deployment `car-monit-backend` + Svc 9989 | `car-monit/backend:jib-07fc087a`（Jib，214MB） | 源码 backend master `07fc087a` |
| Flink 作业（手工 java -jar） | Deployment `car-monit-flink-job` | `car-monit/flink-tools:kind`（多阶段，403MB） | 消费 `device-raw-data` → PG opt3 + outbox |
| OutboxRelay（手工 java -jar） | Deployment `car-monit-flink-cdc` | `car-monit/flink-cdc:kind`（多阶段，121MB） | `--mode=outbox` 轮询 outbox → Kafka |
| SearchSyncJob（手工 java -jar） | Deployment `car-monit-flink-search-sync` | `car-monit/flink-tools:kind`（classpath=tools+search-sync） | Kafka `search-sync-v2-*` → ES `trail-fitting-v2-*` |
| 造数模拟器（手工 java -jar） | Job `car-monit-simulator-10k`（一次性） | `car-monit/flink-simulator:kind`（多阶段，111MB） | `--mode=produce` 产出 1 万轨迹 |

关键配置（Deployment env 覆盖 secret 中的地址；Secret `car-monit-env` 仍由 `/srv/env/wsl-prod.env` 现场生成，不提交仓库）：
- api：`SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_URL=jdbc:postgresql://car-monit-pg18:5433/traffic?currentSchema=jl_data01...`、`SPRING_DATA_REDIS_HOST=car-monit-redis`、`SPRING_KAFKA_BOOTSTRAP_SERVERS=car-monit-kafka:9092`、`ELASTICSEARCH_HOST=car-monit-es`、`SYSBASE_URL=http://car-monit-backend:9989`。
- backend：`SPRING_DATASOURCE_DRUID_MASTER_URL=...currentSchema=carmonit...`、`REDIS_HOST=car-monit-redis`、`VEHICLE_MONITOR_BASE_URL=http://car-monit-api:9902`、`LOG_PATH=/tmp`（logback 默认 `/home/ruoyi/logs` 不存在会导致启动失败）。
- 密码同源：Secret `car-monit-pg-auth` 的 `POSTGRES_PASSWORD` 取自 env 文件中 `SPRING_DATASOURCE_DRUID_MASTER_PASSWORD`（宿主/集群同一数据库密码，脚本运行时注入，不落盘）。

## 2. 镜像瘦身：Docker 多阶段构建 + Google Jib

- 公共 `jlink` 最小 Java 21 运行时（`dockerfiles/java21-slim.Dockerfile`，多阶段：`eclipse-temurin:21-jdk-alpine` 生成裁剪 JRE → `alpine:3.20`）：`--add-modules java.se,jdk.unsupported,jdk.crypto.ec,jdk.zipfs,jdk.charsets,jdk.localedata,jdk.management,jdk.management.agent,jdk.naming.dns,jdk.net,jdk.httpserver,jdk.security.auth,jdk.security.jgss,jdk.xml.dom,jdk.random,jdk.naming.rmi`，并 `apk add fontconfig ttf-dejavu`（RuoYi 验证码 AWT 依赖字体，否则 `/captchaImage` 报 `Fontconfig head is null`）。
- **Google Jib**（`jib-maven-plugin 3.4.4`，`dockerfiles` 无 Dockerfile，直接 `jib:dockerBuild` 进宿主 Docker）：api/backend 以本地 registry `localhost:5000/car-monit/java21-slim:21-alpine` 为 base，仅叠加 `app.jar` 层；entrypoint 直接 `java ... -jar /app/app.jar`，日志目录 `-DLOG_HOME=/tmp`、`LOG_PATH=/tmp`。
- **多阶段 Docker**：Flink tools/simulator/cdc 与 front 均基于 slim 运行时/静态资源裁剪阶段；PG 镜像用 `alpine` 阶段整理 SQL 再由 `postgres:18.7` 拷贝；front stage1 删除 `*.map`。
- 体积对比（宿主 docker 实测）：

| 镜像 | 原方案（jre-jammy / 原 Dockerfile） | 新方案 | 降幅 |
| :--- | :---: | :---: | :---: |
| Java 基础运行时 | 287MB（eclipse-temurin:21-jre-jammy） | **97.6MB**（java21-slim:21-alpine） | -66% |
| car-monit-api | 397MB | **208MB**（Jib） | -48% |
| car-monit-backend | 403MB | **214MB**（Jib） | -47% |
| flink-tools | ~592MB（jre-jammy+305MB jar） | **403MB** | -32% |
| flink-simulator | ~313MB | **111MB** | -65% |
| flink-cdc | ~323MB | **121MB** | -63% |
| car-monit-front | nginx+静态全量 | **85.4MB** | — |
| car-monit-pg-opt3 | postgres:18.7 474MB | **480MB**（含 4.3MB opt3 SQL + carmonit 备份） | +6MB |

## 3. api 最近提交梳理与复现步骤

### 3.1 最近提交（`docs/unified-lakehouse-v1`，部署版本 `80ecb43b`）

| 提交 | 说明 |
| :--- | :--- |
| `83d8c4ea` / `aa78f2dd` | 合并 DBX 分卷得到 legacy 权威基准 `docs/jl_data01-2026-12-29.sql`（29 表） |
| `90f62849` | 以 backend 12-29 同步基础数据并合并非子集流水 |
| `6032cc14` / `c6ba7fbf` / `02a53539` | 去 dim 直连 ODS 主键、轨迹 v3 遗留项、复现脚本整理（去 `/tmp` 硬编码） |
| `3737f4ad` | 修复 UUID 32 位校验/checkpoint 存储与内部查询接口签名，补 backend29 导入脚本 |
| `96376072` | **opt3 主提交**：去 dim 直连 ODS 与 codev3 吞吐优化、`zdata_trail_cid_anchor`/`zdata_trail_fitting_patch`、pointUuid 回查（`TrailPointController /trail/point/{uuid}`）、CDC/ES 适配、COPY FREEZE 方案与交接文档 `docs/flink/77-*` |
| `862324e7` / `e892776f` / `8896d7c4` / `d51490a3` / `e0dfddd5` / `aeb8d76f` | opt3 复现/质量抽检/50M COPY FREEZE A/B 基准/生产配置与三端恢复脚本加固（`34/35/36` 脚本） |
| `767a5412` / `43d84190` / `80ecb43b` | `29` 启动脚本修复：实测 Kafka 末端 offset、兼容 Flink REST `status` 字段、移除多余 decode |

### 3.2 opt3 表结构与初始化（本集群实测可用）

`api` 仓库 `deploy/sql/opt3/` 四个 SQL 即完整可初始化：
1. `01_schema_jl_data01_ctl.sql`：自带 `public.tinyint` domain 与 `pg_systimestamp()` shim、`ctl`(8 表) + `jl_data01`(130 表，含按 `entime` 月分区 `zdata_trail_fitting_v3_p202509..p202701` 与默认分区) DDL；
2. `02_seed_dictionary.sql`：基础字典（section 88 / gantry 1558 / toll 327 / location 2325 / code_map 149 等）；
3. `03_opt3_perf_indexes.sql`：热路径索引/BRIN/部分索引；
4. `00_comments_backfill.sql`：表/字段注释补全。
另将宿主 PG 导出的 `carmonit` schema（89 表，含 admin 等）作为 `50_carmonit.sql` 一并烘焙进 `car-monit/pg-opt3:kind`；新 PVC 首次启动由官方 entrypoint 按文件名顺序执行全部 SQL（实测 `jl_data01=130 / ctl=8 / carmonit=89`，seed 全部成功）。
> 复现于任意新库：按上述 5 个 SQL 顺序执行即可；无需 legacy `jl_data01` 全量导入，也不需要 Citus 扩展。

### 3.3 标准复现步骤（脚本在 `runtime-logs/wsl-kind-cilium/`）

```bash
# 0. 停止 WSL 旧 systemd/compose 服务（已执行）
bash 34-stop-wsl-services.sh && docker stop cmt-pg18
# 1. 从最新 api/backend 源码构建可执行 jar（JDK21 + Maven，WSL ext4 暂存）
bash 24-build-app-jars.sh          # api pro-business-api-1.0.jar / backend ruoyi-admin.jar
bash 35-build-flink-jars.sh        # flink-trail-tools/simulator/cdc/search-sync 1.0.0 jar
# 2. 多阶段/最小运行时 + Jib 镜像
bash 37-build-slim-runtime.sh      # java21-slim:21-alpine 并推本地 registry localhost:5000
bash 38-build-jib-images.sh        # car-monit/api:jib-80ecb43b、car-monit/backend:jib-07fc087a
bash 39-build-middleware-flink-images.sh  # pg-opt3/front/flink-tools/simulator/cdc
# 3. 镜像导入 Kind（首次全量 42-load-images.sh；增量 42b-load-updated-images.sh）
# 4. 部署全栈（Secret 生成 + PG/Redis/Kafka/ES + API/backend/front + Flink job）
bash 43-deploy-car-monit-fullstack.sh
# 5. 部署 OutboxRelay + SearchSyncJob 并冒烟
bash 47-deploy-streaming.sh
# 6. 造数模拟器 produce 模式产出 1 万轨迹（K8s Job）
bash 48-run-produce-10k.sh         # 参数：--mode=produce --trips=10000 --rate=200 --duration=900 --time-scale=600
#    --start=2026-12-31T16:00:00Z(2027-01-01 00:00 CST) --dup-rate=0.02 --drain-seconds=180 --vehicle-pool=20000 --seed=20270101
# 7. 链路指标与全链路验收
bash 49-check-pipeline.sh          # Kafka lag/PG/Outbox/ES 轮询
bash 50-verify-fullchain.sh        # 23 项断言 → fullchain-10k-report.txt
```

关键命令参数（Flink job，见 `k8s/40-flink-job.yaml`）：`job --kafka-bootstrap=car-monit-kafka:9092 --kafka-topic=device-raw-data --group-id=flink-trail-kind-opt3-v1 --startup-mode=earliest --jdbc-url=... --schema=jl_data01 --parallelism=2 --checkpoint-dir=file:///data/flink-ckpt --redis.enabled=true --redis.host=car-monit-redis --sink.outbox.enabled=true --jdbc.batch.size=2000 --jdbc.flush.interval.ms=2000 --sink.raw.native-bulk.enabled=true --trail.close.debounce.ms=10000 --trail.split.idle-close.ms=30000 --trail.publish.idle.ms=45000 --trail.dedup.ttl.ms=1800000 --sink.trail.sql.chunk.size=500`。
OutboxRelay：`--mode=outbox --bootstrap-servers=car-monit-kafka:9092 --schema=jl_data01 --batch=500`；SearchSyncJob：`-cp tools.jar:search-sync.jar com.ruoyi.flink.sync.SearchSyncJob --bootstrap-servers=... --topics=search-sync-v2-flow,fee,trail,dlq --es=http://car-monit-es:9200 --sink-parallelism=1 ...`。

## 4. 1 万轨迹全链路实测结果（2027-01-01，23/23 通过）

模拟器输出（`produce-10k.log`）：字典路网加载 `43 路线 / 1558 门架 / 327 收费站 / 172 服务区 / 88 路段`；`trips=10008`（目标 10000 + 0.02 重复率）、逻辑事件 `141232`、`sentAck=141232`、`failed=0`、`dup=2885`、逻辑时间 `2026-12-31T16:00Z → 2027-01-01T02:03Z`（CST 00:00→10:03，全部落在 p202701）。

| 环节 | 实测结果 |
| :--- | :--- |
| Kafka `device-raw-data` | 4 分区，offset 合计 144117（141232+2885 重复），消费组 `flink-trail-kind-opt3-v1` **lag=0** |
| PG `zdata_trail_fitting` | **10008** 行，distinct cid=10008，重复 cid=**0**；version_no：v1 9729(97%)/v2 275/v3 4；point_count 合计 141232（avg 14.1，min 4，max 71）；trailpoints_bin 非空 10008/10008；trail_type 0:8016 / 1:1992 |
| 锚点/增量 patch | `zdata_trail_cid_anchor`=10008 且与轨迹 cid 全部 join 命中；`zdata_trail_fitting_patch`=283 条，均为 `LATE_POINT`（与 v2/v3 修订 279 条吻合） |
| ODS 落库 | flow_addcode 43744 / fee_records_01 38938 / stationcapture 20016 / provcapture 14357 / fee_station_enter 10008 / fee_station_exit 10008 / border_vehicle_weight 3857 |
| Outbox → Kafka → SearchSync → ES | `search_sync_outbox` 10291 条全部 `status=1(SENT)`、pending=0、retry>0=0；ES 索引 `trail-fitting-v2-202701` docs=**10008**（deleted 283，单节点 replica 未分配为 yellow），抽样文档 `trail:<cid>` 存在且 `envehicleid`/`plate` 与 PG 一致（鄂EFX75T） |
| API 内部接口（19902） | 外部 `/base/**` 无 token 返回 200（本机 env `TRAFFIC_AUTH_ENABLED=false` 设计如此）；内部 `/api/v1/internal/**` 无 token=403，带 `X-Internal-Token`=200；list 总数与 DB 一致（fee 38938 / flow 43744 / fitting 10008）；fitting detail(cid)=200；`/api/v1/internal/trail/point/{datauuid}?stateType=GantryCapture` 回查 data 非空（pointUuid=`01a2ccd5-1ac6-7a7f-8f9f-5dfcf6687bc5`） |
| Backend（19989） | `/captchaImage` 200（修复字体后）；Redis 读 captcha + `/login` `code=200`（admin，token 长度 184）；`/base/fitting/list` total=10008、`/base/fitting/{cid}` 200、`/base/snapshotflow/list` code=200 total=11282；`/getInfo` 未带 token 返回 401 |
| Front（18080） | `/` HTTP 200（6671B）；`/prod-api/captchaImage` 200；携带 token 经 `/prod-api/base/fitting/list` total=10008；`/prod-api/getInfo` 200 user=admin；Windows 经 WSL port-forward 访问 `localhost:18080` HTTP 200 |
| 日志 | Flink job / OutboxRelay（除 Kafka 客户端 telemetry 的 UnsupportedVersion DEBUG 告警）/ SearchSync / api / backend ERROR 计数均为 0 |

报告文件：`fullchain-10k-report.txt`（23 PASS / 0 FAIL）、`pipeline-10k-report.txt`、`produce-10k.log`。

## 5. 遇到的问题与修复（实测排障）

1. **Kafka Pod 启动失败**：KRaft `KAFKA_CONTROLLER_QUORUM_VOTERS=1@car-monit-kafka:9093` 在 Pod 未 Ready 时 Service 无 Endpoints，报 `NoRouteToHost`；改 `1@127.0.0.1:9093`（单 Pod 同网络命名空间）后正常。
2. **Jib 精简镜像启动缺模块**：`NoClassDefFoundError: jdk/net/ExtendedSocketOptions`（Lettuce/Netty）→ jlink 增补 `jdk.net/jdk.httpserver/jdk.security.auth/jdk.security.jgss/jdk.xml.dom/jdk.random/jdk.naming.rmi` 并重建 base/镜像。
3. **RuoYi `/captchaImage` 500**：`Fontconfig head is null`（alpine 运行时无字体）→ 运行时阶段 `apk add --no-cache fontconfig ttf-dejavu`，经 front `/prod-api/captchaImage` 也验证 200。
4. **backend CrashLoop**：logback 默认 `/home/ruoyi/logs` 不存在 → Deployment `LOG_PATH=/tmp`、Jib entrypoint `-Druoyi.profile=/tmp`。
5. **模拟器 Job 报 `Unrecognized option: --mode=produce`**：镜像 entrypoint 为 `java ...` 直接追加 args，Job 需显式传 `-jar /app/flink-trail-simulator-1.0.0.jar`；修正 `k8s/43-simulator-job.yaml`。
6. **api 既有非阻断 SQL 报错**：`operator does not exist: character varying = smallint` 等来自业务 SQL/库表类型差异，日志级别/后台任务不影响主链路；另本机 `TRAFFIC_AUTH_ENABLED=false` 导致外部 `/base/**` 无鉴权（与既有 WSL 环境一致）。

## 6. 当前状态与恢复

- Kind 运行中：`car-monit` 11 个 Pod（api/backend/front×2/pg/redis/kafka/es/flink-job/flink-cdc/search-sync；simulator Job Completed）+ 之前 CNCF 组件（argocd 7、kyverno 4、monitoring 11、keda 3）已从临时缩容恢复。WSL 内存 `8.3Gi used / 11Gi`，`available 3.4Gi`。
- WSL 原 systemd/compose 服务保持停止；如需恢复旧方式（注意会与 Kind 内服务争用内存与数据一致性，不建议同时运行）：
  `docker start cmt-pg18 redis-single es9 kafka4.4 && sudo systemctl start car-monit-api car-monit-backend front-new-ha-vip-proxy`。
- 如需清理 Kind 内全栈：`kubectl --context kind-cilium-lab delete namespace car-monit`（会删 PVC `car-monit-pg18-data`/`car-monit-kafka-data`）；保留 `runtime-logs` 证据与镜像即可重放。
- 本地 registry 仅用于 Jib base 构建（`localhost:5000`），可用 `docker rm -f kind-registry` 清理（37 脚本会在需要时重新拉起）。
- CNCF 临时缩容与恢复记录：`cncf-replicas.before`、脚本 `41-scale-down-cncf.sh` / `51-restore-cncf.sh`（DaemonSet 通过临时 nodeSelector 摘流，恢复时移除）。
