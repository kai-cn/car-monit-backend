#!/usr/bin/env bash
# @description 使用 WSL 已安装的 JDK 21 构建 car-monit-api docs/unified-lakehouse-v1 分支
#              （该分支根 pom java.version=21，unified-contract release 21，必须用 JDK 21 构建）。
# @author Tencent Hunyuan Hy
# @date 2026-12-22 15:25:00
# @usage bash build-api-jdk21.sh
set -euo pipefail
export JAVA_HOME="${JAVA_HOME:-/usr/lib/jvm/java-21}"
export PATH="$JAVA_HOME/bin:$PATH"
ROOT=/mnt/d/work/IdeaProjects/car-monit-api
LOG=/mnt/d/work/runtime-logs/wsl-prod-ha/api-build-lakehouse.log
cd "$ROOT"
{
  echo "=== JAVA_HOME=$JAVA_HOME ==="
  java -version 2>&1
  mvn -version 2>&1 | head -3
  echo "=== started $(date '+%F %T') ==="
  mvn -B -DskipTests package
  echo "=== exit=$? $(date '+%F %T') ==="
} > "$LOG" 2>&1 || { tail -n 60 "$LOG"; exit 1; }
tail -n 35 "$LOG"
echo "--- artifacts ---"
find . -path '*/target/*.jar' -maxdepth 4 -printf '%p %s %TY-%Tm-%Td %TH:%TM\n' 2>/dev/null | sort | tail -10
