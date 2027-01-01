<!--
@description WSL 共享开发环境总览：发行版、系统配置、语言工具链、Docker 容器与原生服务、
             网络访问规则、运维脚本、故障排查。供 car-monit-backend / car-monit-api 及
             其他项目统一引用，避免各项目重复记录环境信息。
@author Tencent Hunyuan Hy
@date 2026-12-29 11:05:00
-->

# WSL 共享开发环境说明

> 本文件是**环境的唯一事实来源**（Single Source of Truth）。各项目文档只引用本文件，不再重复记录版本号、端口、路径。
> 适用主机：Windows 11 26H2 + WSL2 openEuler 24.03 LTS SP4，镜像网络（mirrored）。
>
> **单一本地仓库（2026-12-29 起）**：代码仓库只保留 Windows 侧 `D:\work\IdeaProjects\car-monit-backend-new`、
> `D:\work\IdeaProjects\car-monit-api`；WSL 通过 `/mnt/d/work/IdeaProjects/...` 挂载访问并作为运行环境。
> 原 WSL 克隆 `/home/dev/IdeaProjects/car-monit-*` 及过时 jar/SQL 备份/日志/构建产物已清理。
>
> **`/mnt/d` 性能约定**：`/mnt/d` 是 9p/drvfs（实测小文件读/写比 ext4 慢 1~2 个数量级），因此源码与文档保留在
> Windows 仓库（`/mnt/d` 只用于读写源码/git），**构建在 `/srv/car-monit/build`（rsync 后本地 Maven）、运行期 jar 在
> `/srv/car-monit/runtime`、运行日志在 `/srv/car-monit/logs`**；systemd 单元已指向本地 ext4 路径。
>
> **runtime-logs 统一管理**：唯一 git 管理目录为 `D:\work\IdeaProjects\car-monit-backend-new\runtime-logs`；
> `D:\work\runtime-logs` 为指向该目录的 Windows junction，API 仓库原 `runtime-logs` 历史文件已迁入 `runtime-logs/api/`；
> 合并/忽略规则与 I/O 基准见 `runtime-logs/README.md`。
>
> **构建 staging 与 Flink/Iceberg**：`/srv/car-monit/build/{backend,api,flink,lakehouse}` 仅放精简源码用于构建
> （backend 7.2MB/932 文件、api 3.6MB/438 文件、flink 3.6MB/242 文件、lakehouse 844KB/59 文件），不用于运行；
> Flink 运行归档在 `/srv/car-monit/runtime/flink`、日志 `/srv/car-monit/logs/flink`，`/srv/car-monit/flink-deploy`
> 为指向 runtime/flink 的兼容链接；Flink 与 Iceberg/Lakehouse 无 systemd 单元，Flink 为手动脚本管理的
> `flink-trail-job` MiniCluster 进程，Lakehouse 为 Docker Compose project `lakehouse`（容器 `lakehouse-ingest/api/iceberg-rest/postgres/kafka/minio`）。
> 详见 `docs/jdk-migration/09-build-staging-and-flink-lakehouse.md` 与 API 仓库 `docs/flink/72-WSL本地构建部署改造与单元清单-20261229.md`。

## 1. 系统与资源

| 项 | 值 |
|---|---|
| 发行版 | openEuler 24.03 LTS SP4 |
| 用户 | dev（日常开发与构建）；root 仅系统管理，无 Rust/uv |
| WSL 内存 | `/mnt/c/Users/abelz/.wslconfig`: `memory=4GB`，`swap=4GB`，`processors=6` |
| 网络模式 | `networkingMode=mirrored` + `dnsTunneling=true` + `firewall=true` + `autoProxy=false` |
| 主机内存 | 14.8 GB，开机占用约 4 GB；WSL 内存不能设太大 |
| 物理磁盘（Windows） | **C: 200 GB，剩 5.9 GB**；**D: 275.7 GB，剩 36.8 GB**（`Get-CimInstance Win32_LogicalDisk` 实测，2026-12-04） |
| WSL 虚拟磁盘 | `/dev/sdd` 显示 1007 GB / 可用 921 GB，但这是 WSL 的虚拟块设备，**不等于物理剩余**；C 盘仅剩 5.9 GB，大型构建/镜像注意控制 |

**镜像网络关键规则**：

- WSL 内**原生进程**监听 `0.0.0.0` 的端口 → Windows `127.0.0.1:端口` 直接可达
- Docker **bridge** 容器端口（docker-proxy 绑定 `172.18.0.1`）→ **不镜像到 Windows**
- Docker **host 网络**容器端口 → 直接可达
- 因此**所有需要 Windows 访问的有状态服务容器一律用 `--network host`**

## 2. 语言工具链（全局，dev 用户）

| 工具 | 版本 | 路径 / 环境变量 |
|---|---|---|
| Go | 1.27.4 | `GOROOT=/usr/local/go`、`GOPATH=/home/dev/go`；`go` 已通过 alternatives 指向新版 |
| Rust | stable 1.100.0 | `CARGO_HOME=/home/dev/.cargo`、`RUSTUP_HOME=/home/dev/.rustup`；root 的 Rust 已删除 |
| Python | 3.15.2（uv 管理） | `uv` 在 `/home/dev/.local/bin`，解释器 `/home/dev/.local/share/uv/python/cpython-3.15.2-linux-x86_64-gnu/bin/python3.15` |
| GitHub CLI | 2.106.0 | `/usr/local/bin/gh`，认证在 `/home/dev/.config/gh/hosts.yml`（scopes: gist/repo/workflow） |
| Java | OpenJDK 21（BiSheng 21.0.13） | Maven 3.6.3 |
| Docker | 系统服务 | `docker.service` 开机自启 |

**注意**：WSL 重启后 GitHub DNS 会被污染为 `127.0.0.1`，导致 gh/git TLS 失败。执行 `sudo bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/fix-gh-dns.sh` 修复（见 §6）。

## 3. Docker 容器（有状态服务）

### 3.1 当前运行的服务（全部 `--network host` + `restart=unless-stopped`）

| 容器 | 镜像 | 端口 | 数据目录 | 凭据 / 备注 |
|---|---|---|---|---|
| `mysql8.0`（legacy profile） | mysql:8.0.30 | 3307 | `/srv/mysql_wsl/data` (1.3G) | root/root，库 `carmonitdb`；历史兼容码表（如 api plate_color），**不再是 backend 主库**（backend 已切 cmt-pg18）；默认不启动 |
| `gauss3.0`（legacy profile） | enmotech/opengauss:3.0.0 | 5432（HA 5433） | `/data/opengauss` (1.4G) | gaussdb/OpenGauss@123，库 `RuoYi`；由 compose 管理，与 `cmt-pg18` 的 5433 冲突，默认不启动 |
| `oracle11g` | helowin/oracle_11g | 1521 | `/srv/oracle/oradata` (1.6G) | SYSTEM/oracle、RVSYSTEM/oracle；SID/服务名 `helowin`，已瘦身 2.3G→1.6G |
| `es9` | `docker.1ms.run/library/elasticsearch:9.5.7` | 9200 | `/srv/es/data` | single-node，无认证，cluster=green；7.17 旧数据备份在 `/srv/backups/es-data-7.17.13-20261215`；由 `/srv/compose/wsl-services/docker-compose.yml` 托管（2027-01-02 容器名已对齐） |
| `kafka4.4` | `docker.1ms.run/apache/kafka:4.4.0` | 9092 | `/srv/kafka/data` (bind) | advertised=127.0.0.1:9092，KRaft 单节点；topic 数据已从容器可写层迁出；由 `/srv/compose/wsl-services/docker-compose.yml` 托管（2027-01-02 容器名已对齐） |

> **WSL Docker 集群部署模板（2027-01-02 新增）**：Kafka 3 节点 KRaft（19092/19094/19096）、ES 3 节点（19200-19202/19300-19302）、
> Flink 2.2.1 单机（JM+TM，18081）与 HA（3 ZooKeeper+2 JM+TM，18081/18082）的 compose 配置位于 `/srv/compose/wsl-ha/`
> （仓库镜像 `runtime-logs/wsl-docker-ha/compose/`），实机验收报告与复跑脚本见 `runtime-logs/wsl-docker-ha/REPORT.md`。
> 运行集群测试前可执行 `runtime-logs/wsl-docker-ha/171-kind-apps-scale.sh down` 临时缩容 kind 业务 Deployment，测试后 `restore`。
>
> **Redis / PG / CDC / Lakehouse 模板（2027-01-02 后续新增）**：
> - Redis：单机沿用 `/srv/compose/wsl-services`；HA 为 `redis-ha-compose.yml`（6 节点 Cluster 7000-7005，conf 由 172 生成）。
> - PG：单机沿用 `wsl-services` pg18（`cmt-pg18`，5433）；HA 为 `pg-ha-compose.yml`（3 etcd + 3 Patroni + PG，镜像 `car-monit/patroni-pg18:1.0` 由 181e 构建）。
> - Flink CDC（OutboxRelay）：`cdc-single-compose.yml` / `cdc-ha-compose.yml`（2 实例 SKIP LOCKED）；kind 对应 `k8s/41-flink-cdc.yaml` 与 `k8s/41a-flink-cdc-ha.yaml`（2 副本+反亲和+PDB）。
> - Lakehouse：`lakehouse-single-compose.yml` / `lakehouse-ha-compose.yml`（Iceberg REST/ingest/api 多副本+Nginx，本地 warehouse 共享目录，契约/注册表/样本由 172 准备）；kind 对应 `k8s/50-lakehouse-common.yaml` + `50-lakehouse-single.yaml` / `50-lakehouse-ha.yaml`（镜像 `car-monit-lakehouse:kind` 由 194 构建并加载）。
> - 每个组件的单机/HA 实机验收均已在 WSL 通过，详见 `runtime-logs/wsl-docker-ha/REPORT.md` 第 4-6 节。
>
> **镜像治理与本地 registry（2027-01-01 落地）**：`car-monit-registry`（registry:2，宿主 5000）已接入 kind 网络，
> `/srv/car-monit/kind/certs.d/<registry>/hosts.toml` 配置本地 registry 优先 mirror；kind 节点按节点最小集保留镜像（当前仅保留本节点运行 Pod 所需镜像+系统镜像），
> 其余镜像（含缩容到 0 的 CNCF 栈）只在本地 registry 保留 1 份；宿主 Docker 仅保留 WSL Compose 引用镜像与构建基础。
> 新增/变更镜像操作见 `runtime-logs/wsl-image-mgmt/IMAGE-MANAGEMENT.md` 第 6 节；WSL 重启后若 Redis Cluster 为 CLUSTERDOWN，先执行 `runtime-logs/wsl-kind-cilium/136-repair-cluster-meet.sh` 再重启 backend。

### 3.2 原生服务（systemd）

| 服务 | 端口 | 配置 | 数据 |
|---|---|---|---|
| `redis-single`（compose 容器） | 6379 | `/srv/redis/etc/redis-single.conf`，`maxmemory 256mb`、`volatile-lru`、AOF everysec | `/srv/redis/data/single` | 镜像 `docker.1ms.run/redis:8.2`；原生 `redis-single.service` 已停用 |

**Redis Cluster（备用，当前未运行）**：

- 6 节点，端口 **7000–7005**，systemd 单元模板 `redis-cluster@.service`
  （配置 `/srv/redis/etc/redis-cluster-%i.conf`，数据 `/srv/redis/data/cluster/`）
- 当前状态：7000–7005 全部 closed；`redis-cluster@multi-user.service` 处于 failed
  （历史误用 unit 名，正常应按端口启动 `redis-cluster@7000` … `@7005`）
- 与单节点互斥（都用 6379 之外的端口，但脚本 `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/switch-redis-mode.sh` 会停/启对应模式）：

  ```bash
  bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/start-redis-cluster.sh       # 启动 6 节点
  bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/stop-redis-cluster-default.sh # 停止
  bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/switch-redis-mode.sh cluster  # 切到 cluster（会停 single/6379）
  bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/switch-redis-mode.sh single   # 切回 single（当前模式）
  ```

### 3.3 停止的容器（保留数据，按需启动）

| 容器 | 用途 | 状态 |
|---|---|---|
| `pg16` / `pgtest` | PostgreSQL 16 备用 | Exited |
| `redis7` | Redis 容器版（与原生 6379 端口冲突，未用） | Created |
| `k3d-v3-*`（4 个） | K3s 测试集群 | Exited；数据在 `k3d-v3` 网络与 volumes 中，**镜像模式不影响集群内部通信，但 Windows 访问 6443 受影响** |

### 3.4 本地 Docker 镜像清单（2026-12-04 实测）

| 镜像 | 大小 | 拉取时间 | 说明 |
|---|---|---|---|
| `docker.1ms.run/library/mysql:9.7.4.1` | 923 MB | 10 天前 | **新拉取**，MySQL 9.7（未创建容器） |
| `docker.1ms.run/apecloud/opengauss:7.0.0` | 1.24 GB | 2 周前 | **新拉取**，计划迁移目标的 openGauss 7.0（未创建容器） |
| `docker.1ms.run/library/mongo:9.0.8` | 1.13 GB | 3 周前 | **新拉取**，MongoDB 9.0（未创建容器） |
| `postgres:16-alpine` | 295 MB | 3 周前 | pg16/pgtest 容器使用 |
| `redis:7-alpine` | 39.6 MB | 3 周前 | redis7 容器（未运行） |
| `apache/kafka:4.0.0` | 425 MB | 20 个月前 | kafka4.0 容器 |
| `elasticsearch:7.17.13` | 623 MB | 3 年前 | es7 容器 |
| `mysql:8.0.30` | 449 MB | 4 年前 | mysql8.0 容器 |
| `enmotech/opengauss:3.0.0` | 480 MB | 4 年前 | gauss3.0 容器 |
| `helowin/oracle_11g` | 6.85 GB | 10 年前 | oracle11g 容器 |
| `k3d-io/k3d-tools/proxy:5.9.0`、`rancher/k3s:v1.35.5-k3s1` | 合计 ~350 MB | 6 个月前 | k3d 集群 |

**重要**：新拉的 `mysql:9.7.4.1`、`opengauss:7.0.0`、`mongo:9.0.8` 只是镜像，未运行容器，不占用端口。

### 3.5 Windows 侧访问方式

| 服务 | Windows 地址 |
|---|---|
| MySQL | `127.0.0.1:3307` |
| GaussDB | `127.0.0.1:5432` |
| Oracle | `127.0.0.1:1521`（服务名 helowin） |
| ES | `127.0.0.1:9200` |
| Kafka | `127.0.0.1:9092` |
| Redis | `127.0.0.1:6379` |
| backend / api | `127.0.0.1:9989` / `9902`（Java 原生进程） |

## 4. Java 服务（项目级，非 Docker）

> 2026-12-29 起 backend 与 api 统一使用 **JDK 21 / Spring Boot 4.1.2**，由 systemd 托管，
> 主数据源均为 `cmt-pg18`（5433）。backend 详细迁移与环境说明见
> `docs/jdk-migration/06-backend-springboot4-jdk21-migration.md` 与 `07-backend-wsl-environment.md`。

| 服务 | 端口 | jar | 启动要点 |
|---|---|---|---|
| backend | 9989 | `/mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/target/ruoyi-admin.jar` | `car-monit-backend.service`，JDK21（`/usr/lib/jvm/java-21/bin/java`），`EnvironmentFile=/srv/env/wsl-prod.env`，profile `druid`，PG18 schema `carmonit`；Boot4 已无 `--spring.main.allow-circular-references` |
| api | 9902 | `/mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/target/pro-business-api-1.0.jar` | `car-monit-api.service`，JDK21，`EnvironmentFile=/srv/env/wsl-prod.env`，PG18 schema `jl_data01`，`spring-kafka 4.1.2` / `kafka-clients 4.4.0` |

启动/构建/校验脚本（全部 JDK21）：`runtime-logs/backend-boot4-jdk21/build-backend-jdk21.sh`、
`verify-version-alignment.sh`、`restart-backend-systemd.sh`、`verify-runtime.sh`；
systemd 单元生成：`runtime-logs/wsl-prod-ha/start-services.sh`。

## 5. 数据备份

`/srv/backups/`（187M，保留 7 天）：

| 目录 | 内容 |
|---|---|
| `mysql/` | `mysqldump --all-databases`（38M） |
| `gauss/` | 物理 tar（136M；镜像缺 `libcjson.so.1`，gs_dump 不可用） |
| `redis/` | AOF 目录 tar（11M） |
| `oracle/` | RVSYSTEM dmp（1.8M）+ DDL SQL（1.2M）+ 导出日志 |

脚本：`/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-backup-stateful.sh`

## 6. 运维脚本索引（均在 `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/`）

| 脚本 | 用途 |
|---|---|
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-start-all-services.sh` | 后台启动所有容器 + Java 服务（快速返回，避免长命令触发 WSL 会话终止） |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-quick-check.sh` | 短超时检查服务状态 |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-smoke-services.sh` | 端点冒烟测试 |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-expose-ports-to-windows.sh` | socat 转发 bridge 容器端口到 Windows（host 网络容器不需要） |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-recreate-db-hostnet.sh` | MySQL/GaussDB 重建为 host 网络 |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-recreate-es-hostnet.sh` | ES 重建为 host 网络 + 数据卷 |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-recreate-kafka-hostnet.sh` | Kafka 重建为 host 网络 + advertised 修复 |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-recreate-oracle-hostnet.sh` | Oracle 重建为 host 网络（保留数据） |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/shrink-oracle-tablespaces.sh` | Oracle 表空间瘦身（2.3G→1.6G） |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/export-oracle-rvsystem.sh` | Oracle RVSYSTEM schema 导出（dmp + DDL） |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/fix-gh-dns.sh` | 修复 WSL 重启后 GitHub DNS 污染（gh/git TLS 失败） |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/install-gh-wsl.sh` | 安装配置 GitHub CLI |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/scripts/build-wsl-caged.sh` | systemd-run cgroup 编译 Go/Rust（MemoryMax=10G，防 WSL 重启） |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-boot4-jdk21/build-backend-jdk21.sh` | JDK21 构建 backend（clean package，支持 `--skip-tests`），输出 class major |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-boot4-jdk21/verify-version-alignment.sh` | 校验 backend/api POM 与 jar 共用中间件版本一致、class major=65 |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-boot4-jdk21/restart-backend-systemd.sh` | 修正后端 systemd 单元为 JDK21、移除旧循环依赖参数并重启就绪探测 |
| `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-boot4-jdk21/verify-runtime.sh` | 校验两端 systemd/JDK21/HTTP/端口/ES 版本与 backend jar 依赖 |

## 7. 故障排查速查

| 现象 | 原因 | 处理 |
|---|---|---|
| 一编译 WSL 就退出 | 编译进程不受资源约束 | `bash /mnt/d/work/IdeaProjects/car-monit-backend-new/scripts/build-wsl-caged.sh go\|rust` |
| gh/git 报 `x509: certificate signed by unknown authority` | DNS 污染为 127.0.0.1 | `sudo bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/fix-gh-dns.sh` |
| Windows 连不上某端口 | Docker bridge 端口不镜像 | 容器改 `--network host` 或 socat 转发 |
| Oracle `ORA-12528` 实例 BLOCKED | 控制文件版本不一致 / listener HOST 空 | 同步控制文件 + `HOST=0.0.0.0` + `alter system register` |
| Oracle `ORA-28000` 账号锁定 | 密码尝试过多 | `alter user RVSYSTEM account unlock` |
| WSL 内存突然只剩 3.8G | `/mnt/c/Users/abelz/.wslconfig` 被重置为 4GB | 改回 8GB 后需 `wsl --shutdown`（用户确认再执行） |
| Java 服务启动缺密钥 | fail-fast 配置 | 从 `/srv/env/wsl-prod.env` 注入 `JWT_SECRET`、`EXPORT_DOWNLOAD_SECRET` 等；本地脚本 `wsl-start-all-services.sh` 已自动 source 受控 env |
| Maven/Gradle 编译失败 | PATH 非登录 shell 未加载 | `source /home/dev/.bashrc` 或显式绝对路径 |

## 8. 重启 WSL 后的恢复顺序

```bash
# 1. 修复 GitHub DNS（如需访问 GitHub）
sudo bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/fix-gh-dns.sh

# 2. 启动所有服务
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-start-all-services.sh

# 3. 如需 Windows 访问 bridge 容器（现已全部 host 网络，通常不需要）
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-expose-ports-to-windows.sh

# 4. 验证
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-quick-check.sh
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-smoke-services.sh
```

## 9. Windows 侧 runtime-logs（历史运维资料）

WSL 内的 `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/` 是仓库内的脚本/日志目录；**Windows 侧另有一套独立的历史运维资料**：

| 项 | 值 |
|---|---|
| 路径 | `/mnt/d/work/runtime-logs/`（Windows: `D:\work\runtime-logs\`） |
| 规模 | 474 个文件，约 222 MB |
| 用途 | 早期 CI/CD、native/CICD 验证、parity 对比、Windows 侧推送脚本、token/凭据缓存、备份等 |
| 典型内容 | `*-parity-compare.py`、`wsl-git-askpass.sh`、`wsl-commit-push-clean.sh`、`backend-ddl/`、`cicd-artifacts/`、`backup/`、`v3-*-token.txt` 等 |
| 凭据 | 早期脚本引用 `D:\work\runtime-logs\gh_cred.py` / `.gh_token_cache`，但当前这些文件已不存在；**WSL 侧的凭据以 `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/gh_cred.py` 与 `/home/dev/.config/gh/hosts.yml` 为准** |

**使用原则**：Windows 侧 runtime-logs 是历史归档，只读参考即可；新脚本统一放 WSL 仓库的 `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/`，避免两套路径漂移。如需复用 Windows 侧脚本，先确认其引用的路径与凭据是否仍有效。

更详细的历史排障记录见 `/mnt/d/work/IdeaProjects/car-monit-backend-new/.workbuddy/memory/2026-11-30.md` 与各专题文档（`/mnt/d/work/IdeaProjects/car-monit-backend-new/docs/wsl-stateful-services-optimization.md`、`/mnt/d/work/IdeaProjects/car-monit-backend-new/docs/wsl-oracle-k3d.md` 等）。


---

## 10. 2026-12-15 镜像固化与 compose 接管

### 10.1 统一编排

- 编排文件：`/srv/compose/wsl-services/docker-compose.yml`，敏感变量在同级 `.env`（600）。
- 项目名 `wsl-services`；日常操作：`cd /srv/compose/wsl-services && docker compose up -d / ps / logs <svc> / stop <svc>`。
- 默认服务：`og7`、`kafka4.0`、`es7`、`cmt-pg18`、`cmt-mosquitto`、`redis-single`。
  `mysql8.0` 与 `gauss3.0` 在 `legacy` profile（`docker compose --profile legacy ...`），默认不启动。
- 容器名保持历史标识，镜像 tag 以 `image:` 字段为准；`wsl-start-all-services.sh` 已改为调用 compose，
  `wsl-quick-check.sh` 增加 5433/9200/15432/1883 端口检查。

### 10.2 镜像固化与数据持久化

| 服务 | 镜像 | 数据位置 | 说明 |
|---|---|---|---|
| `og7` | `docker.1ms.run/apecloud/opengauss:7.0.0` | `/srv/opengauss7/data`（bind） | 原 `og7-data` named volume 880M 与可写层 630M 程序文件均已迁出；`rvsystem` 库 204 表 / 1911 行迁移前后一致；通信端口 15432；旧卷已删除 |
| `kafka4.0` | `docker.1ms.run/apache/kafka:4.4.0` | `/srv/kafka/data`（bind） | 原数据实际在可写层 `/tmp/kafka-logs`，已迁出并设 `KAFKA_LOG_DIRS`；4 个 topic 与消费组保留 |
| `es7` | `docker.1ms.run/library/elasticsearch:9.5.7` | `/srv/es/data`（bind） | 7.17 数据目录备份至 `/srv/backups/es-data-7.17.13-20261215`；新版重新建索引 |
| `redis-single` | `docker.1ms.run/redis:8.2` | `/srv/redis/data/single`（bind） | 原生 8.10.3 服务已停用；其 AOF 为 RDB v15，8.2 无法读取，旧缓存备份至 `/srv/backups/redis-single-8.10.3-20261215`，新版从空缓存启动 |
| `cmt-pg18` | `car-monit/pg18-citus:14.2` | `/srv/pg18/data`（bind） | PG 18.7 + Citus 14.2，5433，`jl_data01` schema 31 表完好 |
| `cmt-mosquitto` | `docker.1ms.run/library/eclipse-mosquitto:2.0` | `cmt-mosquitto-data` external volume | 配置仍从 Windows 仓库 bind mount |

### 10.3 已知约束

- `gauss3.0` 除 5432 外还会监听 HA 端口 5433；`cmt-pg18` 占用 5433，因此二者不能同时运行。
  需要 api 旧主库时先 `docker compose -f /srv/compose/wsl-services/docker-compose.yml stop cmt-pg18`，
  再 `docker compose --profile legacy start gauss3`。
- `k3d-v3-*`、`sys-edge-*`、`user-nginx` 分别由 k3d / IoTDA 边缘守护进程管理，不纳入本 compose。
- DaoCloud `docker.m.daocloud.io` 作为 `docker.1ms.run` 拉取卡住时的回退源；镜像拉取后统一 `docker tag` 回
  `docker.1ms.run/...` 固化名称，不改变 `deploy/images.env` 口径。


---

## 11. jl_data01 从 openGauss 3.0 迁移到 openGauss 7（2026-12-15）

- 源：`gauss3.0` 容器 `RuoYi` 库的 `jl_data01` schema（56 表 / 20,344 行 / 库 64 MB；**不是** cmt-pg18 里 1.7 亿行那份）。
- 目标：`og7` 容器（15432）新建 `RuoYi` 库，角色 `gaussdb`，**必须 `DBCOMPATIBILITY='PG'`**：
  Oracle 兼容模式（`sql_compatibility=A`）下 `''` 被当成 NULL、`date` 映射为 `timestamp(0)`，导入会失败。
- 方法：gauss3 自带 `gs_dump`（需先 `export LD_LIBRARY_PATH=/usr/local/opengauss/lib`，否则报缺 `libcjson.so.1`）
  导出 plain SQL；把 56 个 text COPY 数据块转换为 INSERT（openGauss 7 的 COPY 把空字段一律当 NULL，
  3.0 的空字段是空字符串，直接 COPY 会触发 NOT NULL 失败）；再以 PG 兼容库导入。
- 校验：56/56 表逐表 `count(*)` 一致、合计 20,344 行；空字符串保留（4 行空 org_id、0 行 NULL）；
  目标库 38 MB，`sql_compatibility=PG`。
- 备份：`/srv/backups/gauss/jl_data01-20261215.sql`（原始 dump）、`jl_data01-20261215-insert.sql`（转换后）。
- 迁移期间临时停 `cmt-pg18` 以释放 gauss3.0 的 HA 端口 5433，结束后已恢复 `cmt-pg18`（`jl_data01` 31 表完好），
  `gauss3.0` 保持停止（legacy profile）。
- 镜像重复说明：DaoCloud 拉取后 `docker tag` 回 `docker.1ms.run/...`，同一 IMAGE ID 两个仓库名，
  不重复占空间；可删的是 DaoCloud tag 本身。


---

## 12. 镜像清理与 docker.1ms.run 稳定性（2026-12-15/16）

### 12.1 已清理的过时镜像

- 删除容器 `redis-rv`（Exited）、`redis7`（Created）；删除镜像 `redis:7-alpine`(39.6MB)、
  `apache/kafka:4.0.0`(425MB)、`docker.elastic.co/elasticsearch/elasticsearch:7.17.13`(623MB)。
- 删除 3 个 DaoCloud 重复 tag（`redis:8.2`/`kafka:4.4.0`/`elasticsearch:9.5.7`）——与 `docker.1ms.run/...` 是同一 IMAGE ID，
  释放 0 字节，仅消除重名；固化 tag 保留。
- 保留：`docker.1ms.run/library/mysql:9.7.4.1`(923MB)、mongo 9.0.8、k3d 镜像（按需再清）；
  `e196166926b0` 是 `car-monit/pg18-citus:14.2` 的父镜像，不能 prune。

### 12.2 docker.1ms.run/redis:8.2 拉取卡死原因

- Registry API：`https://docker.1ms.run/v2/redis/manifests/8.2` 正常（200，1.18s，10 轮全 200，平均 1.15s），
  返回多架构 manifest；amd64 的 7 层 blob URL 会 **307 重定向到 `cloudfront-docker-cf.mrs.1ms.run/...`**。
- 直接用 Python urllib 跟随跳转到 CDN 被 Cloudflare 拒绝：`error code: 1010`（指纹/机器人拦截）。
- 用 curl 跟随跳转、20 轮 Range 抽样：1ms 的 3 个样本层分别有 **2/20、0/20、1/20 返回 307（无数据）**，
  平均 3.3~4.9s、最大 12.6s；DaoCloud 同 digest 同层 **20/20 返回 206**，平均 1.4~1.6s、最大 2.9s。
- 多镜像低频抽样进一步触发 `HTTP 429 TOOMANYREQUESTS / 上游限流`（postgres:18.7、kafka:4.4.0、opengauss:7.0.0）。
- **结论**：卡死不在 Docker 客户端或本地网络，而在 1ms 的 CDN 重定向链路：Cloudflare 1010 拦截 +
  偶发 307 不给数据 + 上游限流 429。该镜像站的 manifest 可用，但 blob 下载不稳定；
  可用 `docker.m.daocloud.io` 拉取后 `docker tag` 回固化名作为回退。

### 12.3 客户端版本核对

- API / backend 模块（Spring Boot 4.1.2 / spring-kafka 4.1.2）：已统一 `kafka-clients 4.4.0`，与 broker 4.4.0 同版。
- Flink 模块：`kafka-clients 4.4.0`（与 broker 同版），`jedis 4.3.2`（RESP2，Redis 8.2 兼容），**不需要升级**。
- API / backend 模块 Redis：`lettuce-core 7.5.2.RELEASE` + `spring-data-redis 4.1.2` + `jedis 7.4.1`，均新于服务端要求，**不需要升级**。
- ES 客户端：backend 已从 HLRC 7.15.2 迁移到官方 Java API Client + RestClient `9.5.7`（与 api / 服务端一致），不再携带 HLRC 与冲突 JNA。
