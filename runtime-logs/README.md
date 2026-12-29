<!--
@description runtime-logs 单一 git 管理目录说明：合并 Windows D:\work\runtime-logs、原 API runtime-logs、
              backend runtime-logs 的脚本/文档；定义日志、jar、构建缓存的 WSL 本地 ext4 运行路径与性能约定。
@author Tencent Hunyuan Hy
@date 2026-12-29 13:30:00
-->

# runtime-logs 统一管理说明（canonical）

本目录（Windows `D:\work\IdeaProjects\car-monit-backend-new\runtime-logs`，WSL `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs`）
是 car-monit 运维脚本、迁移记录与证据的唯一 git 管理目录。

## 1. 三个来源的合并关系

| 来源 | 处置 |
| --- | --- |
| backend 仓库 `runtime-logs/` | 保留为主目录（已有脚本/文档/历史证据与 `.gitignore` 规则） |
| `D:\work\runtime-logs` | 可复用脚本/文档合并到 `windows-ops/` 与 `wsl-prod-ha/`（含 `v3-ops` 构建脚本）；过时日志/构建产物/证据/备份/凭据忽略；目录改造成指向本目录的 Windows junction，旧路径继续可访问且统一受 git 管理 |
| api 仓库 `runtime-logs/` | 5 个历史文档迁入 `runtime-logs/api/`，API 仓库不再单独维护 runtime-logs（提交 `24bd4d80`） |

## 2. 不再入库的内容

- 运行日志：`*.log` / `*.out` / `*.err`（运行时日志已迁到 WSL 本地 `/srv/car-monit/logs/`）；
- 构建产物与二进制：`target/`、`*.jar`、`*.class`、`*.zip`、第三方 `PSTools` 等；
- 历史对比证据/快照：`crosslang-evidence/`、`junit-*`、`local-junit*/`、`local-rerun*/` 等；
- SQL dump/备份与临时调试 SQL（`*.sql` 备份、schema dump、`tmp/`）；
- 凭据/敏感文件：`*.token*`、`*.pem`、`.gh_token*`、`*.reg` 系统备份等；
- `node_modules/`、`__pycache__/` 等依赖缓存。

## 3. Windows `/mnt/d` 性能与运行期本地化

WSL 挂载 Windows D 盘为 `9p/drvfs`（`trans=fd, cache=0x5`），实测（2026-12-29）相对 WSL ext4：

| 场景 | WSL ext4 `/home/dev` | `/mnt/d/work` | 差异 |
| --- | --- | --- | --- |
| 64MB dd 写入（fsync） | 0.064s | 0.365s | /mnt/d 慢约 5.7x |
| 64MB dd 读取 | 0.012s | 0.276s | /mnt/d 慢约 23x |
| 300 个小文件创建+写 | 0.024s | 0.780s | /mnt/d 慢约 32x |
| 300 个小文件读 | 0.005s | 0.710s | /mnt/d 慢约 142x |
| 300 个小文件删除 | 0.004s | 0.412s | /mnt/d 慢约 103x |

因此采用如下分层，兼顾“Windows 唯一源码仓库”和“WSL 运行性能”：

- **源码/文档**：唯一事实来源仍在 Windows `D:\work\IdeaProjects\car-monit-backend-new`、`car-monit-api`，WSL 通过 `/mnt/d/...` 访问；
- **构建**：脚本先把源码 rsync 到 WSL 本地 `/srv/car-monit/build/{backend,api}`（无 `.git`，临时构建缓存）再 Maven 构建，产物回写仓库 `target/` 并部署到 `/srv/car-monit/runtime/...`；
- **运行期 jar**：`/srv/car-monit/runtime/backend/ruoyi-admin.jar`、`/srv/car-monit/runtime/api/pro-business-api-1.0.jar`（systemd ExecStart 只读本地 ext4）；
- **运行日志**：`/srv/car-monit/logs/backend/backend-prod.log`、`/srv/car-monit/logs/api/api-prod.log`（systemd 追加写本地 ext4）；
- **兼容旧路径**：`D:\work\runtime-logs` 作为指向本目录的 junction，保持旧 Windows 命令可访问，且不再存在无 git 管理的第二份数据。

### 3.1 精简 rsync 与 Flink / Lakehouse 运行路径

- backend/API Maven staging 已改为模块白名单（只同步 Maven 必需文件，`--delete-excluded` 清旧文件，构建后清理 target）：
  `/srv/car-monit/build/backend` 473MB/9993 files → **7.2MB/932 files**；
  `/srv/car-monit/build/api` 779MB/25080 files → **3.6MB/438 files**。
- build 目录只做构建、不运行；Flink/Lakehouse 采用同一分层：
  - Flink：build `/srv/car-monit/build/flink`（3.6MB/242 files），runtime `/srv/car-monit/runtime/flink`（8 个模块 jar、archive-classes、archive.cp、运维脚本），logs `/srv/car-monit/logs/flink`；`/srv/car-monit/flink-deploy` 已改为指向 runtime/flink 的兼容链接；脚本位于 API 仓库 `car-monit-flink/scripts/wsl/`（`build-flink.sh`/`start-flink-job.sh`/`stop-flink-job.sh`/`run-produce.sh`/`collect-evidence.sh`/`run-iceberg-archive.sh`）。Flink 无 systemd unit，按需脚本启动。
  - Lakehouse（Iceberg）：build `/srv/car-monit/build/lakehouse`（844KB/59 files），runtime `/srv/car-monit/runtime/lakehouse`（wheel + compose 构建上下文）；脚本 `car-monit-lakehouse/scripts/wsl-build-deploy.sh`（默认只构建部署，可 `--docker` 构建镜像；Docker Compose project `lakehouse`，容器 `lakehouse-kafka/minio/postgres/iceberg-rest/ingest/api`，无 systemd unit）。
  - 详细单元清单与脚本说明见 API 仓库 `docs/flink/72-WSL本地构建部署改造与单元清单-20261229.md` 及 backend `docs/jdk-migration/09-build-staging-and-flink-lakehouse.md`。

## 4. 常用入口脚本

- `backend-boot4-jdk21/build-backend-jdk21.sh [--skip-tests]`：本地 ext4 构建 + 回写/部署 jar；
- `wsl-prod-ha/build-api-jdk21.sh`：API 本地 ext4 构建 + 回写/部署 jar；
- `wsl-prod-ha/start-services.sh [--restart]`：部署仓库 target jar 到本地 runtime，重写 systemd 单元并启动；
- `backend-boot4-jdk21/restart-backend-systemd.sh`：仅部署/重启 backend（同步本地路径与日志）；
- `backend-boot4-jdk21/verify-version-alignment.sh`：版本对齐与数据面依赖清理门禁；
- `backend-boot4-jdk21/verify-runtime.sh`：systemd/JDK21/HTTP/本地 runtime jar/端口校验。
