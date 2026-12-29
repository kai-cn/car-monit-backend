#!/usr/bin/env bash
# @description 在 WSL 内使用 JDK 21 构建 car-monit-backend（master）完整可执行 jar
# @author Tencent Hunyuan Hy
# @date 2026-12-29 10:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-prod-ha/build-backend.sh
set -euo pipefail
ROOT=/mnt/d/work/IdeaProjects/car-monit-backend-new
LOG=/mnt/d/work/runtime-logs/wsl-prod-ha/backend-build.log
export JAVA_HOME="${JAVA_HOME:-/usr/lib/jvm/java-21}"
export PATH="$JAVA_HOME/bin:$PATH"
cd "$ROOT"
{ echo "=== started $(date '+%F %T') ==="; java -version 2>&1; mvn -version 2>&1 | head -3; mvn -B -DskipTests package; echo "=== exit=$? $(date '+%F %T') ==="; } > "$LOG" 2>&1
tail -n 30 "$LOG"
ls -la ruoyi-admin/target/ruoyi-admin.jar
