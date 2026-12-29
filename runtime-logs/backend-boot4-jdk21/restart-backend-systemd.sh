#!/usr/bin/env bash
# @description 将 car-monit-backend 的 systemd 单元 ExecStart 统一到 JDK 21（幂等），
#              清理 Boot4 已废弃的 spring.main.allow-circular-references 参数，重启服务并等待就绪。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 11:05:00
# @usage bash runtime-logs/backend-boot4-jdk21/restart-backend-systemd.sh
# @dependencies systemd、sudo、JDK 21（/usr/lib/jvm/java-21/bin/java）、已构建的 ruoyi-admin.jar
# @sideEffect 修改 /etc/systemd/system/car-monit-backend.service（修改前备份到 /tmp），重启服务
set -euo pipefail

UNIT="${UNIT:-/etc/systemd/system/car-monit-backend.service}"
SERVICE="${SERVICE:-car-monit-backend.service}"
JAVA_BIN="${JAVA_BIN:-/usr/lib/jvm/java-21/bin/java}"
BACKEND_JAR="${BACKEND_JAR:-/mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/target/ruoyi-admin.jar}"
PORT="${PORT:-9989}"

[ -x "$JAVA_BIN" ] || { echo "缺少 JDK 21: $JAVA_BIN" >&2; exit 1; }
[ -f "$BACKEND_JAR" ] || { echo "缺少 backend jar: $BACKEND_JAR" >&2; exit 1; }
sudo test -f "$UNIT" || { echo "找不到 systemd 单元: $UNIT" >&2; exit 1; }

BAK="/tmp/$(basename "$UNIT").bak.$(date '+%Y%m%d%H%M%S')"
sudo cp "$UNIT" "$BAK"

# NOTE: sed 只处理 ExecStart 的 java 绝对路径与该废弃参数；不改变 EnvironmentFile/日志参数。
sudo sed -E -i \
  -e "s#^(ExecStart=)[^ ]*java #\1${JAVA_BIN} #" \
  -e "s# -Dspring\.main\.allow-circular-references=true##g" \
  "$UNIT"

echo "=== systemd unit updated (backup: $BAK) ==="
grep '^ExecStart=' "$UNIT"

sudo systemctl daemon-reload
sudo systemctl reset-failed "$SERVICE" 2>/dev/null || true
sudo systemctl restart "$SERVICE"

ok=0
for i in $(seq 1 60); do
  code=$(curl -s -o /tmp/backend-ready.json -w '%{http_code}' --max-time 3 "http://127.0.0.1:${PORT}/captchaImage" || true)
  if [ "$code" = "200" ]; then
    ok=1
    echo "backend ready after ${i}s (http=${code})"
    break
  fi
  if ! systemctl is-active --quiet "$SERVICE"; then
    echo "service inactive after ${i}s" >&2
    break
  fi
  sleep 1
done

systemctl is-active "$SERVICE"
PID=$(pgrep -f 'ruoyi-admin.jar' | head -1 || true)
if [ -n "$PID" ]; then
  echo "pid=$PID"
  "$(dirname "$JAVA_BIN")/jcmd" "$PID" VM.version 2>&1 | tr '\n' ' '; echo
fi
[ "$ok" = "1" ] || { echo "backend 未在 60s 内就绪，请检查日志" >&2; exit 1; }
