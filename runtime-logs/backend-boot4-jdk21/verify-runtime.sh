#!/usr/bin/env bash
# @description 校验 WSL 中 backend/api 运行时状态：systemd active、JDK 21、HTTP 就绪、
#              backend 必需依赖 PostgreSQL/Redis 连通性、runtime 本地 jar 与仓库 jar 一致、
#              class major 65 与已清理数据面依赖不回流。
#              源码在 Windows 仓库(/mnt/d)，运行期 jar/日志在 WSL 本地 /srv/car-monit（ext4）。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 13:25:00
# @usage bash runtime-logs/backend-boot4-jdk21/verify-runtime.sh
# @dependencies systemd、curl、jcmd（JDK 21）、python3、docker（可选）
# @sideEffect 只读探针，不修改业务数据
set -uo pipefail

JAVA21_HOME="${JAVA21_HOME:-/usr/lib/jvm/java-21}"
REPO_JAR="${BACKEND_JAR:-/mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/target/ruoyi-admin.jar}"
RUNTIME_JAR="${RUNTIME_JAR:-/srv/car-monit/runtime/backend/ruoyi-admin.jar}"
API_RUNTIME_JAR="${API_RUNTIME_JAR:-/srv/car-monit/runtime/api/pro-business-api-1.0.jar}"
FAIL=0

check() { # $1 desc, $2.. command
  local desc="$1"; shift
  if "$@" >/tmp/verify-runtime.out 2>&1; then
    echo "[PASS] $desc"
  else
    echo "[FAIL] $desc ($(head -c 200 /tmp/verify-runtime.out | tr '\n' ' '))"
    FAIL=1
  fi
}

echo "=== systemd ==="
check "car-monit-backend active" systemctl is-active --quiet car-monit-backend.service
check "car-monit-api active" systemctl is-active --quiet car-monit-api.service

echo "=== JVM ==="
BOOT_PID=$(pgrep -f 'ruoyi-admin.jar' | head -1 || true)
API_PID=$(pgrep -f 'pro-business-api-1.0.jar' | head -1 || true)
if [ -n "$BOOT_PID" ]; then
  ver=$("$JAVA21_HOME/bin/jcmd" "$BOOT_PID" VM.version 2>&1 | tr '\n' ' ')
  echo "backend pid=$BOOT_PID $ver"
  case "$ver" in *"JDK 21"*) ;; *) echo "[FAIL] backend 非 JDK21"; FAIL=1;; esac
  tr '\0' ' ' < "/proc/$BOOT_PID/cmdline" | grep -q '/srv/car-monit/runtime/backend/ruoyi-admin.jar' || { echo "[FAIL] backend 未运行本地 runtime jar"; FAIL=1; }
else
  echo "[FAIL] 未找到 backend 进程"; FAIL=1
fi
if [ -n "$API_PID" ]; then
  ver=$("$JAVA21_HOME/bin/jcmd" "$API_PID" VM.version 2>&1 | tr '\n' ' ')
  echo "api pid=$API_PID $ver"
  case "$ver" in *"JDK 21"*) ;; *) echo "[FAIL] api 非 JDK21"; FAIL=1;; esac
  tr '\0' ' ' < "/proc/$API_PID/cmdline" | grep -q '/srv/car-monit/runtime/api/pro-business-api-1.0.jar' || { echo "[FAIL] api 未运行本地 runtime jar"; FAIL=1; }
else
  echo "[FAIL] 未找到 api 进程"; FAIL=1
fi

echo "=== HTTP ==="
code=$(curl -s -o /tmp/verify-captcha.json -w '%{http_code}' --max-time 5 http://127.0.0.1:9989/captchaImage || true)
echo "backend /captchaImage http=$code"
[ "$code" = "200" ] && grep -q '"code":200' /tmp/verify-captcha.json || { echo "[FAIL] backend 未就绪或返回非 200"; FAIL=1; }
code=$(curl -s -o /dev/null -w '%{http_code}' --max-time 5 http://127.0.0.1:9902/ || true)
echo "api / http=$code"
[ "$code" != "000" ] && [ -n "$code" ] || { echo "[FAIL] api 未监听 9902"; FAIL=1; }

echo "=== runtime jar/依赖 ==="
for f in "$RUNTIME_JAR" "$API_RUNTIME_JAR"; do
  if [ -f "$f" ]; then echo "[PASS] $f"; else echo "[FAIL] 缺少本地运行 jar: $f"; FAIL=1; fi
done
if [ -f "$REPO_JAR" ] && [ -f "$RUNTIME_JAR" ]; then
  check "backend runtime jar 与仓库 target jar 一致" cmp -s "$REPO_JAR" "$RUNTIME_JAR"
fi
python3 - "$RUNTIME_JAR" <<'PY' || FAIL=1
import struct, sys, zipfile
z = zipfile.ZipFile(sys.argv[1])
major = struct.unpack(">H", z.read("BOOT-INF/classes/com/ruoyi/RuoYiApplication.class")[6:8])[0]
assert major == 65, f"class major={major}, expected 65"
libs = [n.split("/")[-1] for n in z.namelist() if n.endswith(".jar")]
for must in ("spring-boot-4.1.2.jar", "spring-core-7.0.10.jar", "druid-1.2.28.jar", "postgresql-42.7.14.jar"):
    assert must in libs, f"jar missing {must}"
for bad in ("elasticsearch-", "kafka-clients-", "spring-kafka-", "zstd-jni-", "snappy-java-", "lz4-java-", "shardingsphere-", "mysql-connector-", "p6spy-", "avatica-core-", "jts-core-"):
    leaked = [n for n in libs if n.startswith(bad)]
    assert not leaked, f"jar leaked removed middleware: {leaked[:3]}"
print("jar major=65, key deps OK, removed data-plane deps absent")
PY

echo "=== backend 必需的 PG/Redis 端口 ==="
for p in 5433 6379; do
  if timeout 2 bash -c "echo > /dev/tcp/127.0.0.1/$p" >/dev/null 2>&1; then
    echo "[PASS] port $p open"
  else
    echo "[FAIL] port $p closed"; FAIL=1
  fi
done

echo "=== result ==="
if [ "$FAIL" = "0" ]; then echo "PASS"; else echo "FAIL"; exit 1; fi
