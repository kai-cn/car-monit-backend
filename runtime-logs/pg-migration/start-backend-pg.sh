#!/usr/bin/env bash
# @description 用 PG 数据源手工启动 backend（不走 systemd），用于迁移验证
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration/start-backend-pg.sh
# @sideEffect 前台 nohup 启动 9989，日志写 runtime-logs/pg-migration/backend-pg.log
set -euo pipefail
ROOT=/mnt/d/work/IdeaProjects/car-monit-backend-new
JAR=$ROOT/ruoyi-admin/target/ruoyi-admin.jar
LOG=$ROOT/runtime-logs/pg-migration/backend-pg.log
[ -f "$JAR" ] || { echo "缺少 jar: $JAR" >&2; exit 1; }

set -a
# shellcheck disable=SC1091
source /srv/compose/wsl-services/.env
# shellcheck disable=SC1091
source /srv/env/wsl-prod.env
set +a

# 主库切到 PG：traffic.carmonit
export SPRING_DATASOURCE_DRUID_MASTER_URL="jdbc:postgresql://127.0.0.1:5433/traffic?currentSchema=carmonit&stringtype=unspecified&ApplicationName=carmonit-backend"
export SPRING_DATASOURCE_DRUID_MASTER_USERNAME=postgres
export SPRING_DATASOURCE_DRUID_MASTER_PASSWORD="${PG18_PASSWORD:?}"
export SPRING_DEVTOOLS_RESTART_ENABLED=false
export TZ=Asia/Shanghai

cd "$ROOT"
: > "$LOG"
nohup /usr/bin/java -Xms256m -Xmx768m \
  -Dserver.port=9989 -Duser.timezone=Asia/Shanghai \
  -Dspring.main.allow-circular-references=true \
  -Druoyi.profile=/srv/car-monit/uploadPath \
  -jar "$JAR" >> "$LOG" 2>&1 &
echo "pid=$! log=$LOG"
