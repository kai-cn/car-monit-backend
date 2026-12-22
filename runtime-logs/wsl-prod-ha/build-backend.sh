#!/usr/bin/env bash
# @description 在 WSL 内构建 car-monit-backend（master）完整可执行 jar
# @author Tencent Hunyuan Hy
# @date 2026-12-22 10:35:00
# @usage bash /mnt/d/work/runtime-logs/wsl-prod-ha/build-backend.sh
set -euo pipefail
ROOT=/home/dev/IdeaProjects/car-monit-backend
LOG=/mnt/d/work/runtime-logs/wsl-prod-ha/backend-build.log
cd "$ROOT"
{ echo "=== started $(date '+%F %T') ==="; mvn -B -DskipTests package; echo "=== exit=$? $(date '+%F %T') ==="; } > "$LOG" 2>&1
tail -n 30 "$LOG"
ls -la ruoyi-admin/target/ruoyi-admin.jar
