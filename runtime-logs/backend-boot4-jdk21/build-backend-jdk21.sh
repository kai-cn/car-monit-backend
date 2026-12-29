#!/usr/bin/env bash
# @description 使用 JDK 21 在 WSL 内构建 car-monit-backend（Spring Boot 4.1.2）完整可执行 jar；
#              默认执行 clean package（含单元测试），可加 --skip-tests 跳过测试加速构建。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 11:05:00
# @usage bash runtime-logs/backend-boot4-jdk21/build-backend-jdk21.sh [--skip-tests]
# @dependencies JDK 21（默认 /usr/lib/jvm/java-21，可用 JAVA_HOME 覆盖）、Maven 3.6.3+
# @sideEffect 清理并重写各模块 target/；日志写入 /tmp/backend-boot4-build.log
set -euo pipefail

ROOT_B="${ROOT_B:-/mnt/d/work/IdeaProjects/car-monit-backend-new}"
JAVA_HOME="${JAVA_HOME:-/usr/lib/jvm/java-21}"
LOG="${BUILD_LOG:-/tmp/backend-boot4-build.log}"
SKIP_TESTS=0
[ "${1:-}" = "--skip-tests" ] && SKIP_TESTS=1

[ -x "$JAVA_HOME/bin/java" ] || { echo "缺少 JDK 21: $JAVA_HOME/bin/java" >&2; exit 1; }
[ -f "$ROOT_B/pom.xml" ] || { echo "找不到 backend 仓库: $ROOT_B" >&2; exit 1; }

export JAVA_HOME
export PATH="$JAVA_HOME/bin:$PATH"

cd "$ROOT_B"
echo "=== build backend (JDK 21) ==="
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

JAR="$ROOT_B/ruoyi-admin/target/ruoyi-admin.jar"
[ -f "$JAR" ] || { echo "构建成功但缺少产物: $JAR" >&2; exit 1; }

# 输出 class major 便于确认字节码基线：Java 21 = 65
python3 - "$JAR" <<'PY'
import struct, sys, zipfile
jar = sys.argv[1]
z = zipfile.ZipFile(jar)
b = z.read("BOOT-INF/classes/com/ruoyi/RuoYiApplication.class")
print(f"jar={jar} class_major={struct.unpack('>H', b[6:8])[0]}")
PY
ls -lh "$JAR"
echo "build log: $LOG"
