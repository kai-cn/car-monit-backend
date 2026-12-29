#!/usr/bin/env bash
# @description 部署最新 backend jar 到 WSL 本地 /srv/car-monit/runtime，更新 systemd 单元为 JDK21+
#              本地 ext4 jar/日志路径，清理 Boot4 已废弃的 spring.main.allow-circular-references 参数，
#              重启服务并等待就绪。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 13:25:00
# @usage bash runtime-logs/backend-boot4-jdk21/restart-backend-systemd.sh
# @dependencies systemd、sudo、JDK 21、已构建的 ruoyi-admin.jar
# @sideEffect 复制 jar 到 /srv/car-monit/runtime/backend，修改 systemd 单元（备份到 /tmp）并重启服务
set -euo pipefail

UNIT="${UNIT:-/etc/systemd/system/car-monit-backend.service}"
SERVICE="${SERVICE:-car-monit-backend.service}"
JAVA_BIN="${JAVA_BIN:-/usr/lib/jvm/java-21/bin/java}"
BACKEND_JAR="${BACKEND_JAR:-/mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/target/ruoyi-admin.jar}"
RUNTIME_JAR="${RUNTIME_JAR:-/srv/car-monit/runtime/backend/ruoyi-admin.jar}"
LOG_FILE="${LOG_FILE:-/srv/car-monit/logs/backend/backend-prod.log}"
PORT="${PORT:-9989}"

[ -x "$JAVA_BIN" ] || { echo "缺少 JDK 21: $JAVA_BIN" >&2; exit 1; }
[ -f "$BACKEND_JAR" ] || { echo "缺少 backend jar: $BACKEND_JAR" >&2; exit 1; }
sudo test -f "$UNIT" || { echo "找不到 systemd 单元: $UNIT" >&2; exit 1; }
mkdir -p "$(dirname "$RUNTIME_JAR")" "$(dirname "$LOG_FILE")"
install -m 0644 "$BACKEND_JAR" "$RUNTIME_JAR"

BAK="/tmp/$(basename "$UNIT").bak.$(date '+%Y%m%d%H%M%S')"
sudo cp "$UNIT" "$BAK"

# NOTE: 同步修正 java 路径、jar 路径、WorkingDirectory 与日志路径到 WSL 本地 ext4，避免 /mnt/d I/O 开销。
sudo sed -E -i \
  -e "s#^(ExecStart=)[^ ]*java #\1${JAVA_BIN} #" \
  -e "s# -jar [^ ]+# -jar ${RUNTIME_JAR}#" \
  -e "s#^WorkingDirectory=.*#WorkingDirectory=/srv/car-monit#" \
  -e "s#^StandardOutput=append:.*#StandardOutput=append:${LOG_FILE}#" \
  -e "s#^StandardError=append:.*#StandardError=append:${LOG_FILE}#" \
  -e "s# -Dspring\.main\.allow-circular-references=true##g" \
  "$UNIT"

echo "=== systemd unit updated (backup: $BAK) ==="
grep -E '^(ExecStart|WorkingDirectory|StandardOutput|StandardError)=' "$UNIT"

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
[ "$ok" = "1" ] || { echo "backend 未在 60s 内就绪，请检查日志: $LOG_FILE" >&2; exit 1; }
