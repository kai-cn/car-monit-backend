#!/usr/bin/env bash
# @description 在 WSL 内直接构建 /mnt/d 仓库的 backend jar（含 PG 方言改造）
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration/build-backend.sh
set -euo pipefail
ROOT=/mnt/d/work/IdeaProjects/car-monit-backend-new
LOG=$ROOT/runtime-logs/pg-migration/backend-build.log
cd "$ROOT"
{ echo "=== started $(date '+%F %T') ==="; mvn -B -DskipTests package; echo "=== exit=$? $(date '+%F %T') ==="; } > "$LOG" 2>&1 || true
grep -E "BUILD (SUCCESS|FAILURE)|ERROR|=== exit" "$LOG" | tail -n 40
ls -la ruoyi-admin/target/ruoyi-admin.jar 2>/dev/null || true
