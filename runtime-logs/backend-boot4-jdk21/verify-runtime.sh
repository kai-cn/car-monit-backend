#!/usr/bin/env bash
# @description 校验 WSL 中 backend/api 运行时状态：systemd active、JDK 21、HTTP 就绪、
#              backend 必需依赖 PostgreSQL/Redis 连通性、class major 65 与已清理数据面依赖不回流。
#              注：backend 不再直连 ES/Kafka，ES/Kafka 仅由 api/Flink 数据链路使用。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 11:35:00
# @usage bash runtime-logs/backend-boot4-jdk21/verify-runtime.sh
# @dependencies systemd、curl、jcmd（JDK 21）、python3、docker（可选）
# @sideEffect 只读探针，不修改业务数据
set -uo pipefail

JAVA21_HOME="${JAVA21_HOME:-/usr/lib/jvm/java-21}"
JAR="${BACKEND_JAR:-/mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/target/ruoyi-admin.jar}"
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
else
  echo "[FAIL] 未找到 backend 进程"; FAIL=1
fi
if [ -n "$API_PID" ]; then
  ver=$("$JAVA21_HOME/bin/jcmd" "$API_PID" VM.version 2>&1 | tr '\n' ' ')
  echo "api pid=$API_PID $ver"
  case "$ver" in *"JDK 21"*) ;; *) echo "[FAIL] api 非 JDK21"; FAIL=1;; esac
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

echo "=== jar/依赖 ==="
python3 - "$JAR" <<'PY' || FAIL=1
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
