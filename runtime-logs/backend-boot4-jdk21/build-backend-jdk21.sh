#!/usr/bin/env bash
# @description 使用 JDK 21 构建 car-monit-backend（Spring Boot 4.1.2）完整可执行 jar：
#              Windows 仓库（/mnt/d）作为唯一源码；先 rsync 到 WSL 本地 ext4 构建目录再 Maven 编译，
#              避免在 9p/drvfs 上跑 Maven/大量小文件 I/O；产物回写 Windows 仓库 target 并部署到
#              WSL 本地运行目录 /srv/car-monit/runtime/backend。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 13:25:00
# @usage bash runtime-logs/backend-boot4-jdk21/build-backend-jdk21.sh [--skip-tests]
# @dependencies JDK 21、Maven 3.6.3+、rsync、python3
# @sideEffect 更新 /srv/car-monit/build/backend 构建缓存、Windows 仓库 target jar 与 /srv/car-monit/runtime/backend jar
set -euo pipefail

ROOT_B="${ROOT_B:-/mnt/d/work/IdeaProjects/car-monit-backend-new}"
BUILD_ROOT="${BUILD_ROOT:-/srv/car-monit/build/backend}"
RUNTIME_JAR="${RUNTIME_JAR:-/srv/car-monit/runtime/backend/ruoyi-admin.jar}"
REPO_JAR="${REPO_JAR:-$ROOT_B/ruoyi-admin/target/ruoyi-admin.jar}"
JAVA_HOME="${JAVA_HOME:-/usr/lib/jvm/java-21}"
LOG="${BUILD_LOG:-/srv/car-monit/logs/build/backend-build.log}"
SKIP_TESTS=0
[ "${1:-}" = "--skip-tests" ] && SKIP_TESTS=1

[ -x "$JAVA_HOME/bin/java" ] || { echo "缺少 JDK 21: $JAVA_HOME/bin/java" >&2; exit 1; }
[ -f "$ROOT_B/pom.xml" ] || { echo "找不到 backend 仓库: $ROOT_B" >&2; exit 1; }
command -v rsync >/dev/null || { echo "缺少 rsync" >&2; exit 1; }

export JAVA_HOME
export PATH="$JAVA_HOME/bin:$PATH"
mkdir -p "$BUILD_ROOT" "$(dirname "$RUNTIME_JAR")" "$(dirname "$LOG")" "$(dirname "$REPO_JAR")"

# 仓库 -> WSL 本地构建缓存（不含 .git/target/runtime-logs/docs，避免 9p 上跑 Maven）
rsync -a --delete \
  --exclude='.git' --exclude='target' --exclude='runtime-logs' --exclude='docs' \
  --exclude='.idea' --exclude='*.iml' \
  "$ROOT_B/" "$BUILD_ROOT/"

cd "$BUILD_ROOT"
echo "=== build backend (JDK 21, staging=$BUILD_ROOT) ==="
java -version 2>&1 | head -2
mvn -version 2>&1 | head -3

if [ "$SKIP_TESTS" = "1" ]; then
  MVN_ARGS=(-B -DskipTests clean package)
else
  MVN_ARGS=(-B clean package)
fi

set +e
{
  echo "=== started $(date '+%F %T') ==="
  mvn "${MVN_ARGS[@]}"
  echo "=== exit=$? $(date '+%F %T') ==="
} > "$LOG" 2>&1
rc=$?
set -e
if [ "$rc" -ne 0 ]; then
  echo "构建失败，日志尾部：" >&2
  tail -n 60 "$LOG" >&2
  exit "$rc"
fi

BUILD_JAR="$BUILD_ROOT/ruoyi-admin/target/ruoyi-admin.jar"
[ -f "$BUILD_JAR" ] || { echo "构建成功但缺少产物: $BUILD_JAR" >&2; exit 1; }

install -m 0644 "$BUILD_JAR" "$REPO_JAR"
install -m 0644 "$BUILD_JAR" "$RUNTIME_JAR"

# 输出 class major 便于确认字节码基线：Java 21 = 65
python3 - "$RUNTIME_JAR" <<'PY'
import struct, sys, zipfile
jar = sys.argv[1]
z = zipfile.ZipFile(jar)
b = z.read("BOOT-INF/classes/com/ruoyi/RuoYiApplication.class")
print(f"jar={jar} class_major={struct.unpack('>H', b[6:8])[0]}")
PY
ls -lh "$REPO_JAR" "$RUNTIME_JAR"
echo "build log: $LOG"
