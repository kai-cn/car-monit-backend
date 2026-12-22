#!/usr/bin/env bash
# @description 在 WSL 内构建 car-monit-api（master）pro-business-api 可执行 jar
# @author Tencent Hunyuan Hy
# @date 2026-12-22 10:35:00
# @usage bash /mnt/d/work/runtime-logs/wsl-prod-ha/build-api.sh
set -euo pipefail
ROOT=/home/dev/IdeaProjects/car-monit-api
LOG=/mnt/d/work/runtime-logs/wsl-prod-ha/api-build.log
cd "$ROOT"
{ echo "=== started $(date '+%F %T') ==="; mvn -B -DskipTests package; echo "=== exit=$? $(date '+%F %T') ==="; } > "$LOG" 2>&1
tail -n 30 "$LOG"
find pro-business-api/target -maxdepth 1 -name '*.jar' -printf '%f %s %TY-%Tm-%Td %TH:%TM\n'
