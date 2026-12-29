#!/usr/bin/env bash
# @description 在同一 WSL 会话内完成 MySQL9 迁移实测：启动 backend → 等待日志出现 Started → 调公开端点 → 校验数据 → 清理进程。
#              就绪判据改用日志 "Started RuoYiApplication" 而非 /captchaImage 的 HTTP 200：
#              后者可能在 Druid 连接池预初始化阶段就由独立线程响应，导致时序误判（实测出现过 READY_AFTER=1s 但日志 22.95s）。
# @author Tencent Hunyuan Hy
# @date 2026-12-16 16:24:00
# @usage bash runtime-logs/mysql9-e2e.sh [原始|修正]
# @dependencies mysql97 已导入 carmonitdb；jar 已编译；Java8；curl
# @sideEffect 临时启动并关闭 backend(9989)；结果写入 runtime-logs/mysql9-e2e-result.txt
set -uo pipefail

ROOT_B="/mnt/d/work/IdeaProjects/car-monit-backend-new"
LOG_DIR="$ROOT_B/runtime-logs"
JAR="$ROOT_B/ruoyi-admin/target/ruoyi-admin.jar"
RUN_LOG="$LOG_DIR/backend-mysql9-e2e.log"
RESULT="$LOG_DIR/mysql9-e2e-result.txt"
MODE="${1:-修正}"

BASE='jdbc:p6spy:mysql://127.0.0.1:3308/carmonitdb?useUnicode=true&characterEncoding=utf8&zeroDateTimeBehavior=convertToNull&useSSL=true&serverTimezone=GMT%2B8&allowMultiQueries=true'
URL="${BASE}&allowPublicKeyRetrieval=true"
[ "$MODE" = "原始" ] && URL="$BASE"

: > "$RESULT"
say() { echo "$*" | tee -a "$RESULT"; }
say "MODE=$MODE URL=$URL TIME=$(date '+%Y-%m-%d %H:%M:%S')"

pkill -f 'ruoyi-admin.jar' >/dev/null 2>&1 || true
sleep 2
: > "$RUN_LOG"
cd "$ROOT_B"
env SPRING_DATASOURCE_DRUID_MASTER_URL="$URL" \
    SPRING_DATASOURCE_DRUID_MASTER_PASSWORD='root' \
    SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_PASSWORD='OpenGauss@123' \
    EXPORT_DOWNLOAD_SECRET='local-test-download-secret-0123456789abcdef' \
    java -Xms256m -Xmx768m -Dserver.port=9989 -Dspring.main.allow-circular-references=true \
    -jar "$JAR" > "$RUN_LOG" 2>&1 &
PID=$!
say "BACKEND_PID=$PID"

# NOTE: 以日志中的 Started 行为就绪判据，避免 HTTP 探针在初始化阶段误判。
READY=0
for i in $(seq 1 60); do
  if grep -q 'Started RuoYiApplication' "$RUN_LOG" 2>/dev/null; then
    READY=1
    say "STARTED_AFTER=${i}s"
    break
  fi
  if ! kill -0 "$PID" 2>/dev/null; then
    say "PROCESS_EXITED_EARLY"
    break
  fi
  sleep 1
done
say "READY=$READY"

if [ "$READY" = "1" ]; then
  say "=== /captchaImage (HTTP) ==="
  curl -s -o /tmp/captcha.out -w 'HTTP_CODE=%{http_code}\n' http://127.0.0.1:9989/captchaImage | tee -a "$RESULT"
  say "BODY_HEAD=$(head -c 120 /tmp/captcha.out)"

  say "=== /getInfo (未认证预期 401) ==="
  curl -s -o /tmp/getinfo.out -w 'HTTP_CODE=%{http_code}\n' http://127.0.0.1:9989/getInfo | tee -a "$RESULT"
  say "BODY_HEAD=$(head -c 120 /tmp/getinfo.out)"

  say "=== 直连 MySQL9 校验业务表读取 ==="
  docker exec -i mysql97 mysql -uroot -proot -h127.0.0.1 -P3308 -D carmonitdb -N \
    -e "SELECT COUNT(*) FROM base_config_service_area;" 2>/dev/null | tee -a "$RESULT"

  say "=== MySQL9 processlist 中 carmonitdb 连接数 ==="
  docker exec -i mysql97 mysql -uroot -proot -h127.0.0.1 -P3308 -N \
    -e "SELECT COUNT(*) FROM information_schema.processlist WHERE db='carmonitdb';" 2>/dev/null | tee -a "$RESULT"
fi

say "=== 启动日志关键行 ==="
grep -niE 'Started RuoYiApplication|APPLICATION FAILED|Communications link|Public Key Retrieval|Access denied|Unknown database|ERROR' "$RUN_LOG" | tail -20 | tee -a "$RESULT"

kill "$PID" >/dev/null 2>&1 || true
sleep 2
pkill -f 'ruoyi-admin.jar' >/dev/null 2>&1 || true
say "CLEANUP_DONE"
