<!--
@description WSL 共享开发环境总览：发行版、系统配置、语言工具链、Docker 容器与原生服务、
             网络访问规则、运维脚本、故障排查。供 car-monit-backend / car-monit-api 及
             其他项目统一引用，避免各项目重复记录环境信息。
@author Tencent Hunyuan Hy
@date 2026-12-04 23:10:00
-->

# WSL 共享开发环境说明

> 本文件是**环境的唯一事实来源**（Single Source of Truth）。各项目文档只引用本文件，不再重复记录版本号、端口、路径。
> 适用主机：Windows 11 26H2 + WSL2 openEuler 24.03 LTS SP4，镜像网络（mirrored）。

## 1. 系统与资源

| 项 | 值 |
|---|---|
| 发行版 | openEuler 24.03 LTS SP4 |
| 用户 | dev（日常开发与构建）；root 仅系统管理，无 Rust/uv |
| WSL 内存 | `.wslconfig`: `memory=4GB`，`swap=4GB`，`processors=6` |
| 网络模式 | `networkingMode=mirrored` + `dnsTunneling=true` + `firewall=true` + `autoProxy=false` |
| 主机内存 | 14.8 GB，开机占用约 4 GB；WSL 内存不能设太大 |
| 磁盘 | 1 TB，约 920 GB 可用 |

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
| Java | OpenJDK 8（BiSheng 1.8.0_502） | Maven 3.6.3 |
| Docker | 系统服务 | `docker.service` 开机自启 |

**注意**：WSL 重启后 GitHub DNS 会被污染为 `127.0.0.1`，导致 gh/git TLS 失败。执行 `sudo bash runtime-logs/fix-gh-dns.sh` 修复（见 §6）。

## 3. Docker 容器（有状态服务）

### 3.1 当前运行的服务（全部 `--network host` + `restart=unless-stopped`）

| 容器 | 镜像 | 端口 | 数据目录 | 凭据 / 备注 |
|---|---|---|---|---|
| `mysql8.0` | mysql:8.0.30 | 3307 | `/srv/mysql_wsl/data` (1.6G) | root/root，库 `carmonitdb`；backend 主库 |
| `gauss3.0` | enmotech/opengauss:3.0.0 | 5432 | `/data/opengauss` (1.4G) | gaussdb/OpenGauss@123，库 `RuoYi`；api 主库。计划迁移到 openGauss 7.0 |
| `oracle11g` | helowin/oracle_11g | 1521 | `/srv/oracle/oradata` (1.6G) | SYSTEM/oracle、RVSYSTEM/oracle；SID/服务名 `helowin`，已瘦身 2.3G→1.6G |
| `es7` | elasticsearch:7.17.13 | 9200 | `/srv/es/data` (33M) | single-node，无认证，cluster=green |
| `kafka4.0` | apache/kafka:4.0.0 | 9092 | named volume | advertised=127.0.0.1:9092，KRaft 单节点 |

### 3.2 原生服务（systemd）

| 服务 | 端口 | 配置 | 数据 |
|---|---|---|---|
| `redis-single.service` | 6379 | `/srv/redis/etc/redis-single.conf`，`maxmemory 256mb`、`volatile-lru`、AOF everysec | `/srv/redis/data/single` (69M) |

### 3.3 停止的容器（保留数据，按需启动）

| 容器 | 用途 | 状态 |
|---|---|---|
| `pg16` / `pgtest` | PostgreSQL 16 备用 | Exited |
| `redis7` | Redis 容器版（与原生 6379 端口冲突，未用） | Created |
| `k3d-v3-*`（4 个） | K3s 测试集群 | Exited；数据在 `k3d-v3` 网络与 volumes 中，**镜像模式不影响集群内部通信，但 Windows 访问 6443 受影响** |

### 3.4 Windows 侧访问方式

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

| 服务 | 端口 | jar | 启动要点 |
|---|---|---|---|
| backend | 9989 | `car-monit-backend/ruoyi-admin/target/ruoyi-admin.jar` | `-Dspring.main.allow-circular-references=true`，env: `EXPORT_DOWNLOAD_SECRET`、`SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=root` |
| api | 9902 | `car-monit-api/pro-business-api/target/pro-business-api-1.0.jar` | env: `SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_PASSWORD=OpenGauss@123`；`spring-kafka` 已升 2.8.11 |

## 5. 数据备份

`/srv/backups/`（187M，保留 7 天）：

| 目录 | 内容 |
|---|---|
| `mysql/` | `mysqldump --all-databases`（38M） |
| `gauss/` | 物理 tar（136M；镜像缺 `libcjson.so.1`，gs_dump 不可用） |
| `redis/` | AOF 目录 tar（11M） |
| `oracle/` | RVSYSTEM dmp（1.8M）+ DDL SQL（1.2M）+ 导出日志 |

脚本：`runtime-logs/wsl-backup-stateful.sh`

## 6. 运维脚本索引（均在 `runtime-logs/`）

| 脚本 | 用途 |
|---|---|
| `wsl-start-all-services.sh` | 后台启动所有容器 + Java 服务（快速返回，避免长命令触发 WSL 会话终止） |
| `wsl-quick-check.sh` | 短超时检查服务状态 |
| `wsl-smoke-services.sh` | 端点冒烟测试 |
| `wsl-expose-ports-to-windows.sh` | socat 转发 bridge 容器端口到 Windows（host 网络容器不需要） |
| `wsl-recreate-db-hostnet.sh` | MySQL/GaussDB 重建为 host 网络 |
| `wsl-recreate-es-hostnet.sh` | ES 重建为 host 网络 + 数据卷 |
| `wsl-recreate-kafka-hostnet.sh` | Kafka 重建为 host 网络 + advertised 修复 |
| `wsl-recreate-oracle-hostnet.sh` | Oracle 重建为 host 网络（保留数据） |
| `shrink-oracle-tablespaces.sh` | Oracle 表空间瘦身（2.3G→1.6G） |
| `export-oracle-rvsystem.sh` | Oracle RVSYSTEM schema 导出（dmp + DDL） |
| `fix-gh-dns.sh` | 修复 WSL 重启后 GitHub DNS 污染（gh/git TLS 失败） |
| `install-gh-wsl.sh` | 安装配置 GitHub CLI |
| `build-wsl-caged.sh`（项目根 `scripts/`） | systemd-run cgroup 编译 Go/Rust（MemoryMax=10G，防 WSL 重启） |

## 7. 故障排查速查

| 现象 | 原因 | 处理 |
|---|---|---|
| 一编译 WSL 就退出 | 编译进程不受资源约束 | `bash scripts/build-wsl-caged.sh go\|rust` |
| gh/git 报 `x509: certificate signed by unknown authority` | DNS 污染为 127.0.0.1 | `sudo bash runtime-logs/fix-gh-dns.sh` |
| Windows 连不上某端口 | Docker bridge 端口不镜像 | 容器改 `--network host` 或 socat 转发 |
| Oracle `ORA-12528` 实例 BLOCKED | 控制文件版本不一致 / listener HOST 空 | 同步控制文件 + `HOST=0.0.0.0` + `alter system register` |
| Oracle `ORA-28000` 账号锁定 | 密码尝试过多 | `alter user RVSYSTEM account unlock` |
| WSL 内存突然只剩 3.8G | `.wslconfig` 被重置为 4GB | 改回 8GB 后需 `wsl --shutdown`（用户确认再执行） |
| Java 服务启动缺密钥 | fail-fast 配置 | backend 加 `EXPORT_DOWNLOAD_SECRET`；api 加 GaussDB 密码 |
| Maven/Gradle 编译失败 | PATH 非登录 shell 未加载 | `source /home/dev/.bashrc` 或显式绝对路径 |

## 8. 重启 WSL 后的恢复顺序

```bash
# 1. 修复 GitHub DNS（如需访问 GitHub）
sudo bash runtime-logs/fix-gh-dns.sh

# 2. 启动所有服务
bash runtime-logs/wsl-start-all-services.sh

# 3. 如需 Windows 访问 bridge 容器（现已全部 host 网络，通常不需要）
bash runtime-logs/wsl-expose-ports-to-windows.sh

# 4. 验证
bash runtime-logs/wsl-quick-check.sh
bash runtime-logs/wsl-smoke-services.sh
```

更详细的历史排障记录见 `.workbuddy/memory/2026-11-30.md` 与各专题文档（`wsl-stateful-services-optimization.md`、`wsl-oracle-k3d.md` 等）。
