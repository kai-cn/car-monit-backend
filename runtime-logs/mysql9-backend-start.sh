#!/usr/bin/env bash
# @description 以 MySQL9(3308) 为事务库启动 backend(9989)，用于 8.0→9.7 迁移实测。
#              使用 setsid+nohup 脱离 WSL 会话，避免工具命令返回时后台进程被回收。
#              默认沿用 MySQL8 原始 JDBC 参数；修正参数通过第一个参数"修正"启用。
# @author Tencent Hunyuan Hy
# @date 2026-12-16 16:20:00
# @usage bash runtime-logs/mysql9-backend-start.sh [原始|修正]
# @dependencies mysql97 容器已就绪且 carmonitdb 已导入；jar 已编译；Java8；Redis/ES/Kafka 可用
# @sideEffect 后台启动 java 进程；日志写入 runtime-logs/backend-mysql9-local.log
set -uo pipefail

ROOT_B="/mnt/d/work/IdeaProjects/car-monit-backend-new"
LOG_DIR="$ROOT_B/runtime-logs"
JAR="$ROOT_B/ruoyi-admin/target/ruoyi-admin.jar"
LOG="$LOG_DIR/backend-mysql9-local.log"

BASE='jdbc:p6spy:mysql://127.0.0.1:3308/carmonitdb?useUnicode=true&characterEncoding=utf8&zeroDateTimeBehavior=convertToNull&useSSL=true&serverTimezone=GMT%2B8&allowMultiQueries=true'
FIXED="${BASE}&allowPublicKeyRetrieval=true"
MODE="${1:-原始}"
case "$MODE" in
  修正) URL="$FIXED" ;;
  *)    URL="$BASE" ;;
esac
echo "MODE=$MODE URL=$URL"

if pgrep -f 'ruoyi-admin.jar' >/dev/null 2>&1; then
  echo "backend ALREADY_RUNNING pid=$(pgrep -f 'ruoyi-admin.jar' | head -1)"
  exit 0
fi

cd "$ROOT_B"
setsid nohup env \
  SPRING_DATASOURCE_DRUID_MASTER_URL="$URL" \
  SPRING_DATASOURCE_DRUID_MASTER_PASSWORD='root' \
  SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_PASSWORD='OpenGauss@123' \
  EXPORT_DOWNLOAD_SECRET='local-test-download-secret-0123456789abcdef' \
  java -Xms256m -Xmx768m -Dserver.port=9989 -Dspring.main.allow-circular-references=true \
  -jar "$JAR" > "$LOG" 2>&1 < /dev/null &
echo "backend STARTED pid=$! log=$LOG"
