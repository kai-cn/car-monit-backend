<!--
@description Windows/WSL 两侧 runtime-logs 脚本与文档合并说明：保留可复用的运维/诊断/同步脚本，
             忽略过时日志、构建产物、证据快照、SQL 备份与任何凭据文件。
@author Tencent Hunyuan Hy
@date 2026-12-29 12:00:00
-->

# windows-ops 合并说明

本目录收录从 Windows `D:\work\runtime-logs` 合并进仓库的历史运维脚本与说明文档，避免单机脚本散落在
仓库之外；WSL 侧已将同一批脚本统一到 `runtime-logs/` 与 `runtime-logs/wsl-prod-ha/`。

- 合并来源
  - `D:\work\runtime-logs` 顶层安全脚本：`*.ps1` / `*.py` / `*.sh` / `*.cmd` / `*.md`；
  - `D:\work\runtime-logs\wsl-prod-ha` 中仓库尚不存在的脚本（按原相对路径补入 `runtime-logs/wsl-prod-ha/`）；
  - Windows 仓库原有 `runtime-logs/.export-ca.ps1`、`.find-ca.ps1`（整理为 `export-ca.ps1`、`find-ca.ps1`）；
  - WSL 仓库未入库文档 `docs/在 openEuler 24.03 LTS SP4 上搭建 K3s 集群并分步部署 CNCF 组件.md`。
- 明确忽略（未入库）
  - `*.log` / `*.out` / `*.err`、历史构建与运行日志、临时 pid/lock；
  - `target/`、`*.jar`、`*.class`、`*.zip`、`PSTools` 等第三方二进制工具与构建产物；
  - `crosslang-evidence/`、`junit-*`、`local-junit*/`、`local-rerun*/` 等历史对比证据快照；
  - SQL dump/备份（如 `mysql57_biz_*.sql`、`mysql_dump.sql`、`backend-ddl/*.sql`）与临时调试 SQL；
  - token/password/secret 文件、`*.reg` 系统备份、`steamtools-ca.pem`、`v3-ops` native 构建临时产物；
  - `wsl-prod-ha/e2e/node_modules` 等依赖目录；
  - `wsl-prod-ha` 中已有同路径新版本的文件（保留仓库版本，不覆盖为旧副本）。
- 迁移后的单仓路径
  - backend：Windows `D:\work\IdeaProjects\car-monit-backend-new` ↔ WSL `/mnt/d/work/IdeaProjects/car-monit-backend-new`
  - api：Windows `D:\work\IdeaProjects\car-monit-api` ↔ WSL `/mnt/d/work/IdeaProjects/car-monit-api`
  - 原 WSL `/home/dev/IdeaProjects/car-monit-backend`、`/home/dev/IdeaProjects/car-monit-api` 已删除；
    WSL 仅作为运行环境，通过 `/mnt/d/...` 挂载使用唯一一份 Windows 仓库。
