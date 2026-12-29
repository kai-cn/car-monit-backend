#!/usr/bin/env bash
# @description 在 WSL 内构建 car-monit-api（docs/unified-lakehouse-v1 分支，Boot 4.1.2 / JDK 21）
#              pro-business-api 可执行 jar。
# @author Tencent Hunyuan Hy
# @date 2026-12-22 15:25:00
# @usage bash build-api.sh
# @dependencies WSL 已安装 java-21-openjdk-devel（/usr/lib/jvm/java-21）、Maven
set -euo pipefail
export JAVA_HOME="${JAVA_HOME:-/usr/lib/jvm/java-21}"
export PATH="$JAVA_HOME/bin:$PATH"
ROOT=/mnt/d/work/IdeaProjects/car-monit-api
LOG=/mnt/d/work/runtime-logs/wsl-prod-ha/api-build.log
cd "$ROOT"
{
  echo "=== branch=$(git branch --show-current) commit=$(git rev-parse --short HEAD) JDK=$(java -version 2>&1 | head -1) ==="
  echo "=== started $(date '+%F %T') ==="
  # NOTE: unified-lakehouse-v1 删除了部分旧类/XXL 映射；必须 clean 避免 master 旧构建产物残留污染 jar
  mvn -B -DskipTests clean package
  echo "=== exit=$? $(date '+%F %T') ==="
} > "$LOG" 2>&1
tail -n 35 "$LOG"
find pro-business-api/target -maxdepth 1 -name '*.jar' -printf '%f %s %TY-%Tm-%Td %TH:%TM\n'
