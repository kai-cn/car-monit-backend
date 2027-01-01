<!--
@description 本文件由 AI 辅助编写或维护，用于记录项目实现、验证与交接信息。
@author Tencent Hunyuan Hy
@date 2026-11-22 23:45:04
-->

# car-monit-api 项目长期笔记

> **交接提示（2026-11-17 收尾）**：最新一轮是"云端全接口+资源性能对比"，进度见
> `D:/work/runtime-logs/公开仓库安全加固-任务清单.md` H 段、`公开仓库安全加固-脚本与证据索引.md` H 节、
> 当日日志 `2026-11-17.md` 末节；方法与结果见两仓库 jdk25 分支 `docs/v3/review/11-*.md`。
> 全部 run 已结束、文档已推送、两仓库仍 public。待办仅剩技术增强（backend native Druid AOT、saveRedis 反射、
> Rust/Python 探针、Go 端点对齐、凭据真实轮换）——非阻塞，下一会话从上述 H 段接续即可。
> 原生矩阵/JDK 覆盖任务的已办/待办确认见当日日志 `2026-11-17.md` 末节（含本地提交 hash 与 ext4 性能结论）。

## 分支布局（git worktree）

| 目录 | 分支 | 用途 |
| --- | --- | --- |
| `car-monit-api-java-V3` | `car-monit-api-java-V3` | 主工作区，文档/脚本在此（`docs/v3/`、`scripts/v3/ops/`） |
| `car-monit-api-jdk25` | `car-monit-api-jdk25` | Spring Boot 4.1.2 + JDK25 线 |
| `car-monit-api-jdk21` | `feature/springboot3` | Spring Boot 3.5.6 + JDK21（native 主攻方向） |
| `car-monit-api-jdk17` | `feature/springboot3-jdk17` | Spring Boot 3.5.6 + JDK17（代码已同步，构建未跑） |

## 已确认的技术结论（别再重复验证）

1. **Spring Boot 4 的 native 只支持 Java 25**。JDK17/21 编 Boot4 native 运行必报
   `NativeImageRequirementsException: must support at least Java 25`。JDK17/21 要 native 只能走 Boot3。
2. **Boot3 native 三处不兼容及解法**：Forest 1.8（无 native 支持）→ 换 `RestClient` 整包移除；
   Druid（`setConnectProperties(null)` NPE）→ 清空 `druid.filters`/`connectionProperties` +
   排除 `DruidDataSourceAutoConfigure`；Hibernate Validator（JBoss Logging 反射）→
   排除 `ValidationAutoConfiguration`。
3. **MyBatis-Plus 3.5.18 AOT 全 classpath 扫描**在 fat jar 下会扫出上百个埋雷类 →
   用 `v3-patch-mybatis-aot-scan.py` 字节码改写 `CollectUtils.findMainClasses()` 只认 `-H:Class`。
4. **`native-maven-plugin` 版本校验**：Boot 3.5 BOM 管到 0.10.6 会误判 Mandrel 21，
   必须固定 `1.1.14` + `<requiredVersion>21.0</requiredVersion>`。
5. **JDK25 Boot4 native 已完整跑通**（2026-11-16）：此前"native 内 JDBC 失败"是运行脚本
   漏注入 MySQL 凭据。`PlateColorDictionary` 单独连 MySQL 3307，需要
   `CARMONIT_MYSQL_USERNAME/PASSWORD`（从 `mysql_wsl` 容器 `MYSQL_ROOT_PASSWORD` 运行时读取）；
   主数据源 openGauss 用 `GS_PASSWORD`。验证端口统一 19902，且必须做启动前端口预检。
6. **Boot4 native 只能 Java 25**：JDK21/17 即使 native 构建成功，运行必报
   `NativeImageRequirementsException`；这两个 JDK 的 Boot4 线以 JVM jar 交付，native 走 Boot3。

## 环境硬约束

- 宿主 13.8 GB 内存 / WSL 12 GB。native-image 分析期需 10 GB+，
  **构建前必须 `docker stop es-wsl kafka-wsl mysql_wsl`，只留 `opengauss`**，否则构建从 8 min 劣化到 38 min。
- WSL 发行版名：`openEuler-24.03-LTS-SP4`。
- 端口 9902 被 `[::]:9902`（IPv6 双栈，uid 0，非本项目）占用且 `ss -lntp` 看不到，
  读 `/proc/net/tcp6` 才能定位；**所有 native/JVM 运行验证统一用 19902**。
- 构建脚本第一步必须是 `clean install`，否则已删除类的旧 class 残留会导致 native `NoClassDefFoundError`。

## 关键入口

- 构建：`scripts/v3/ops/v3-native-build-linux.sh <api|backend> <25|21|17> <dir> [label]`
- 运行：`v3-run-native-linux.sh` / `v3-run-jvm-linux.sh`；对比：`v3-compare-native-jvm.sh`
- 业务对比：`D:/work/runtime-logs/v3-ops/v3-compare-business.sh --app api|backend --native <elf> --jar <jar> --java <java> --label <l>`
- 证据日志：`D:/work/runtime-logs/v3-ops/evidence/`（WSL 侧 `/mnt/d/work/runtime-logs/v3-ops/evidence`）
- 主文档：`docs/v3/native-image-cicd-and-runtime-verification.md`（根因全链）
- 进度交接：`docs/v3/boot3-native-progress-and-handover.md`（状态快照，每轮更新这里）
- 公开加固+CICD 验收：`docs/v3/review/09-public-repo-hardening.md`（凭据轮换清单）、
  `docs/v3/review/10-public-cicd-native-verification.md`（本轮全记录）

## 公开仓库 + 云 runner CICD（2026-11-16~17 已验证）
- 两仓库目前 **public**（用户决定公开一段时间，不频繁切换避免风控）；无自动改回 private 的看门狗。
- GitHub 账号账单失败时私有仓库云 runner 全部 job 3s failure、runner_id=0；公开后免费分钟恢复。
- native workflow 在 `jdk{17,21,25}` + `master` 分支；V3 分支是 Boot2/JDK8 无 native profile。
- **native artifact 体积坑**：`find target -perm -u+x -print -quit` 会先命中 9KB libjvm.so shim；
  已改为按 artifactId 精确定位 `target/<module>` + 10MB 下限门禁（否则 artifact 仅 1331B）。
- `native-image-cloud.yml` 支持 `release_tag` 输入直接 `gh release upload`（platform=linux/windows）。
- 云产物 native（368MB）vs 同版 JVM jar：7/7 端点字节级一致；native 启动 2.65s/305MB vs JVM 16.9s/598MB。
- 凭据：本轮 Secrets 用测试值；**公开前必须外部轮换真实凭据**（见 09 号文档），轮换后用
  `D:/work/runtime-logs/update_gh_secrets.py` 更新。HTTPS git push 被网络重置，用 SSH:443 + deploy key。

## WSL 环境事实（2026-12-02 复核，勿再写"本机没有环境"）

**本机全部中间件都跑在 WSL2（`openEuler-24.03-LTS-SP4`，`networkingMode=mirrored`）**，
Windows 侧 `127.0.0.1` 直达，不需要在 Windows 再装一套：

| 服务 | 容器/单元 | 端口 | 库/用途 |
|---|---|---|---|
| openGauss 3.0 | `gauss3.0`（host 网络） | 5432 | api 主库 `RuoYi`（含 `jl_data01`） |
| MySQL 8.0.30 | `mysql8.0`（host 网络） | 3307 | backend 主库 `carmonitdb` |
| Redis 8.10.3 | `redis-single.service`（原生） | 6379 | 共享缓存/JWT |
| Kafka 4.0 | `kafka4.0`（host 网络） | 9092 | `device-raw-data` |
| Elasticsearch 7.17.13 | `es7`（host 网络） | 9200 | 流水/轨迹检索 |

- 2026-12-02 19:00 实测：5 个端口全 OPEN；ES `cluster=green`、3 分片；
  api(9902)/backend(9989) 未启动；openGauss 可达但需密码（空密码被拒）。
- **Agent 沙箱把 `wsl.exe` 列入程序黑名单** → Agent 不能执行 `wsl -d ...`、`docker`、`systemctl`；
  这类命令要用户代跑。TCP/JDBC/HTTP 访问 `127.0.0.1` 不受影响。
- 内存口径三个文档不一致（8GB / 10GB / 12GB），**以 `free -g` 实测为准**；跑 native-image 或
  大批量导入前先 `docker stop kafka4.0 es7`。
- 完整清单与操作方式：`car-monit-api/docs/flink/07-WSL环境与服务清单.md`；
  服务盘点与优化方案：本仓库 `docs/wsl-stateful-services-optimization.md`。

## 最新交接：2026-12-29~31 会话（sessionId 90b31f87e6ab456ea6ff5ad2e7a7d2ad）

详见当日日志 [`2026-12-29.md`](2026-12-29.md)：

- backend 升级 JDK21 / Spring Boot 4.1.2，与 api 对齐全部共用中间件版本；清理 ES/Kafka/CDC/ShardingSphere/全量同步等数据面后 `ruoyi-admin.jar` 161.72MB→110.93MB（-31.4%）。
- 单一本地仓库改为 Windows `D:\work\IdeaProjects\car-monit-{backend-new,api}`（WSL 旧仓库已删）；`runtime-logs` 统一到 backend 仓库并建 junction；构建/运行/日志迁至 WSL ext4 `/srv/car-monit/{build,runtime,logs}`；新增 Flink/Lakehouse WSL 构建部署脚本与文档。
- legacy 种子对比：以 J 为主补入 C 独有 32 门架 + 6 收费站（`000_legacy_seed_merge_c.sql` / 新模型 `008_seed_merge_newmodel_sync.sql`）；`zdata_trail_fitting.trailpoints` 格式一致、`zdata_trail_tracks.trail_points` 版本不一致；J `ods_szdn_service` 完整覆盖 C `dwd_lczt_fwqjcxx`。
- 最新 legacy 导出：api `docs/jl_data01-2026-12-29.sql`（29 表/157 INSERT/14,171 行，含补入 `zdata_trail_unfitting` 1000 行）、backend `docs/sql/carmonitdb-2026-12-29.7z`；历史基准 `docs/jl_data01-26-02-11.sql`、`docs/jl_data01-26-11-30.sql`；均已推送（api `aa78f2dd`、backend `2bc42f8a`）。

## 最新交接：2027-01-01 会话（WSL Docker/Compose 与 kind 全组件）

详见当日日志 [`2027-01-01.md`](2027-01-01.md)、交接 `runtime-logs/HANDOVER-wsl-kind-docker-compose.md`、任务现状/遗留项 `runtime-logs/wsl-docker-ha/TASK-STATUS-and-TODO.md`、验收报告 `runtime-logs/wsl-docker-ha/REPORT.md`、镜像管理 `runtime-logs/wsl-image-mgmt/IMAGE-MANAGEMENT.md`。

- kind `cilium-lab`（namespace `car-monit`）：Kafka 4.4.0 HA 3 节点 KRaft（quorum 3）、ES 9.5.7 HA 3 节点 green、Flink 2.2.1 HA（JM2+TM1，ConfigMap 选主，Job `bfc9ac7b...` RUNNING 7running+1finished）、CNPG PG HA 2/2、Redis Cluster TLS 6 节点、api/backend/front/search-sync 1/1；Flink CDC HA 2/2+PDB（`k8s/41a-flink-cdc-ha.yaml`）。
- kind namespace `lakehouse`：iceberg-rest/ingest/api 各 2 副本 + 3 PDB，全部固定 `cilium-lab-worker` 共享 RWO PVC `lakehouse-warehouse`；镜像 `car-monit-lakehouse:kind`（烘焙 contracts/examples）与 `tabulario/iceberg-rest:1.6.0`；CNPG 库 `iceberg`；warehouse=本地文件系统；表 `bronze.bronze_raw_event` 36 行（Kafka `traffic.raw.v1` RF3/6 分区）。
- WSL `/srv/compose/wsl-ha/`（仓库 `runtime-logs/wsl-docker-ha/compose/`，172 同步生成）：Kafka HA 3（19092/94/96）、ES HA 3（19200-19202/19300-19302）、Flink 单机/HA（18081/18082、3ZK+2JM+TM）、Redis 6 节点 Cluster（7000-7005）、PG Patroni+etcd（镜像 `car-monit/patroni-pg18:1.0`，etcd `--enable-v2`，15441-15443/REST18011-18013）、Lakehouse 单机/HA（本地 warehouse + nginx 18088/18181）、CDC 单机/HA。单机 compose `/srv/compose/wsl-services` 容器名对齐 kafka4.4/es9，基线停止；`car-monit-registry`(registry:2:5000) 运行中。
- 验收脚本 170-194（详见 REPORT）；关键坑：Flink 2.x checkpoint 键 `execution.checkpointing.{storage,dir,savepoint-dir}`、Kafka HA `-Xmx384m`、K8s Service 名为 `lakehouse-api` 触发 `LAKEHOUSE_API_PORT` 注入冲突需 `enableServiceLinks:false`、失效 APIService `v1beta1.external.metrics.k8s.io` 已删、SeaweedFS 3.80 aws-chunked 损坏改用本地 warehouse、Patroni python-etcd 需 etcd `--enable-v2`、Redis --scan 需逐节点。
- 内存约束：12GB WSL，测试前 `171-kind-apps-scale.sh down` 临时缩 api/backend/front/flink-cdc/search-sync，测试后 restore；当前 available ~1.5GB。
- 镜像治理（已完成）：本地 registry `car-monit-registry:5000` 接入 kind 网络并配置 8 个 registry 的 certs.d mirror；46 个集群镜像推本地 registry（47 repos/4.7GB）；节点最小集清理后 control-plane 15→1.5GB(37→10)、worker 17→11GB(47→14)、worker2 19→4.7GB(50→17)，宿主 Docker 17.85→7.78GB（23 镜像）；CNCF 缩容栈仅本地 registry 1 份；3 个 digest 引用 cilium 镜像留节点本地；kubelet 按需从本地 registry 拉取实测通过（alpine 510ms）。清理时 WSL 无响应重启一次，Redis Cluster 出现 CLUSTERDOWN 后用 136 修复，backend 删 Pod 恢复；当前 available ~2.2GB。
- 提交：`6b3d60fe`、`e6036ff1`、`5a8fcc6f`、`6d5d0e52`、`ac16d340` 已推送 `origin/master`（镜像治理文档提交随后推送）。
