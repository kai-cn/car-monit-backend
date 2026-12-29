#!/usr/bin/env bash
# @description 前台启动 backend 指向 MySQL9(3308)，用于复现/验证 JDBC 认证兼容问题。
#              前台运行便于工具捕获完整启动日志；timeout 到期自动退出，避免遗留后台进程。
# @author Tencent Hunyuan Hy
# @date 2026-12-16 16:18:00
# @usage bash runtime-logs/mysql9-backend-foreground.sh [原始|修正] [超时秒数]
# @dependencies mysql97 容器已就绪且 carmonitdb 已导入；jar 已编译；Java8
# @sideEffect 输出到 stdout；不修改源码配置
set -uo pipefail

ROOT_B="/mnt/d/work/IdeaProjects/car-monit-backend-new"
JAR="$ROOT_B/ruoyi-admin/target/ruoyi-admin.jar"
BASE='jdbc:p6spy:mysql://127.0.0.1:3308/carmonitdb?useUnicode=true&characterEncoding=utf8&zeroDateTimeBehavior=convertToNull&useSSL=true&serverTimezone=GMT%2B8&allowMultiQueries=true'
FIXED="${BASE}&allowPublicKeyRetrieval=true"
MODE="${1:-原始}"
SEC="${2:-50}"
case "$MODE" in
  修正) URL="$FIXED" ;;
  *)    URL="$BASE" ;;
esac
echo "MODE=$MODE URL=$URL TIMEOUT=${SEC}s"

cd "$ROOT_B"
timeout "$SEC" env \
  SPRING_DATASOURCE_DRUID_MASTER_URL="$URL" \
  SPRING_DATASOURCE_DRUID_MASTER_PASSWORD='root' \
  SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_PASSWORD='OpenGauss@123' \
  EXPORT_DOWNLOAD_SECRET='local-test-download-secret-0123456789abcdef' \
  java -Xms256m -Xmx768m -Dserver.port=9989 -Dspring.main.allow-circular-references=true \
  -jar "$JAR" 2>&1
echo "JAVA_EXIT=$?"
