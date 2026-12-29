#!/usr/bin/env bash
# @description 使用 JDK 21 构建 car-monit-api（docs/unified-lakehouse-v1，Spring Boot 4.1.2）：
#              Windows 仓库（/mnt/d）作为唯一源码；只 rsync Maven 必需模块（pom.xml + unified-contract +
#              pro-base-common + pro-business-api）到 WSL 本地 ext4 构建目录，不复制多语言子工程/文档/日志；
#              构建只产出 jar，运行由 systemd 从 /srv/car-monit/runtime/api 读取，不在 build 目录运行。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 14:30:00
# @usage bash build-api-jdk21.sh
# @dependencies JDK 21、Maven、rsync
# @sideEffect 更新 /srv/car-monit/build/api（仅 Maven 源码）、Windows API 仓库 target jar 与 /srv/car-monit/runtime/api jar
set -euo pipefail
export JAVA_HOME="${JAVA_HOME:-/usr/lib/jvm/java-21}"
export PATH="$JAVA_HOME/bin:$PATH"
ROOT=/mnt/d/work/IdeaProjects/car-monit-api
BUILD_ROOT="${BUILD_ROOT:-/srv/car-monit/build/api}"
REPO_JAR="$ROOT/pro-business-api/target/pro-business-api-1.0.jar"
RUNTIME_JAR="${RUNTIME_JAR:-/srv/car-monit/runtime/api/pro-business-api-1.0.jar}"
LOG=/srv/car-monit/logs/build/api-build.log
mkdir -p "$BUILD_ROOT" "$(dirname "$RUNTIME_JAR")" "$(dirname "$LOG")" "$(dirname "$REPO_JAR")"
rsync -a --delete --delete-excluded \
  --exclude='target' --exclude='*.iml' --exclude='.idea' --exclude='logs' --exclude='*.log' \
  --include='/pom.xml' \
  --include='/unified-contract/***' --include='/pro-base-common/***' --include='/pro-business-api/***' \
  --exclude='*' \
  "$ROOT/" "$BUILD_ROOT/"
cd "$BUILD_ROOT"
{
  echo "=== source=$ROOT build=$BUILD_ROOT JDK=$(java -version 2>&1 | head -1) ==="
  mvn -version 2>&1 | head -3
  echo "=== started $(date '+%F %T') ==="
  mvn -B -DskipTests clean package
  echo "=== exit=$? $(date '+%F %T') ==="
} > "$LOG" 2>&1 || { tail -n 60 "$LOG" >&2; exit 1; }
BUILD_JAR="$BUILD_ROOT/pro-business-api/target/pro-business-api-1.0.jar"
[ -f "$BUILD_JAR" ] || { echo "构建成功但缺少产物: $BUILD_JAR" >&2; exit 1; }
install -m 0644 "$BUILD_JAR" "$REPO_JAR"
install -m 0644 "$BUILD_JAR" "$RUNTIME_JAR"
tail -n 25 "$LOG"
ls -lh "$REPO_JAR" "$RUNTIME_JAR"
find "$BUILD_ROOT" -type d -name target -prune -exec rm -rf {} +
echo "build staging sources: $(du -sh "$BUILD_ROOT" | cut -f1) ($(find "$BUILD_ROOT" -type f | wc -l) files)"
echo "build log: $LOG"
