#!/usr/bin/env bash
# @description 校验 WSL 中 backend/api 运行时状态：systemd active、JDK 21、HTTP 就绪、
#              Redis/PostgreSQL/ES/Kafka 连通性，以及 backend 正在使用 class major 65 的 jar。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 11:05:00
# @usage bash runtime-logs/backend-boot4-jdk21/verify-runtime.sh
# @dependencies systemd、curl、jcmd（JDK 21）、python3、docker（可选）
# @sideEffect 只读探针，不修改业务数据
set -uo pipefail

JAVA21_HOME="${JAVA21_HOME:-/usr/lib/jvm/java-21}"
JAR="${BACKEND_JAR:-/home/dev/IdeaProjects/car-monit-backend/ruoyi-admin/target/ruoyi-admin.jar}"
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
for must in ("spring-boot-4.1.2.jar", "spring-core-7.0.10.jar", "elasticsearch-java-9.5.7.jar", "kafka-clients-4.4.0.jar", "druid-1.2.28.jar"):
    assert must in libs, f"jar missing {must}"
print("jar major=65, key middleware versions OK")
PY

echo "=== 中间件端口与 ES/Kafka ==="
for p in 5433 6379 9092 9200; do
  if timeout 2 bash -c "echo > /dev/tcp/127.0.0.1/$p" >/dev/null 2>&1; then
    echo "[PASS] port $p open"
  else
    echo "[FAIL] port $p closed"; FAIL=1
  fi
done
ver=$(curl -s --max-time 5 http://127.0.0.1:9200 2>/dev/null | python3 -c 'import sys,json;print(json.load(sys.stdin)["version"]["number"])' 2>/dev/null || true)
echo "es version=$ver"
[ "$ver" = "9.5.7" ] || { echo "[FAIL] ES 版本非 9.5.7"; FAIL=1; }

echo "=== result ==="
if [ "$FAIL" = "0" ]; then echo "PASS"; else echo "FAIL"; exit 1; fi
