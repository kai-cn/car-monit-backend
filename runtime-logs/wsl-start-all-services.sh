#!/usr/bin/env bash
# @description 在 WSL 内一次性启动本地全链路服务：Docker 数据容器（MySQL8/GaussDB/ES）、
#              原生 Redis/Kafka（若未运行）、api(9902) 与 backend(9989) 两个 Java 服务。
#              所有服务以 nohup 后台方式启动，脚本自身快速返回，避免长命令触发工具/WSL 会话超时。
# @author Tencent Hunyuan Hy
# @date 2026-11-30 19:22:00
# @usage bash runtime-logs/wsl-start-all-services.sh
# @dependencies docker、java8、已编译的 jar（ruoyi-admin.jar / pro-business-api-1.0.jar）
# @sideEffect 启动容器与后台 Java 进程；日志写入 runtime-logs/*-local.log

set -uo pipefail

ROOT_B="/home/dev/IdeaProjects/car-monit-backend"
ROOT_A="/home/dev/IdeaProjects/car-monit-api"
LOG_DIR="$ROOT_B/runtime-logs"

start_container() {
  local name="$1"
  if docker ps --format '{{.Names}}' | grep -qx "$name"; then
    echo "$name RUNNING"
  else
    docker start "$name" >/dev/null 2>&1 && echo "$name STARTED" || echo "$name FAILED"
  fi
}

echo "[1/4] 数据容器"
start_container mysql8.0
start_container gauss3.0
start_container es7

echo "[2/4] 原生中间件"
if ! (echo > /dev/tcp/127.0.0.1/6379) >/dev/null 2>&1; then
  /opt/redis-8.10.3/bin/redis-server --daemonize yes --bind 0.0.0.0 --port 6379
  echo "redis STARTED"
else
  echo "redis RUNNING"
fi
if ! (echo > /dev/tcp/127.0.0.1/9092) >/dev/null 2>&1; then
  nohup /opt/kafka/bin/kafka-server-start.sh /opt/kafka/config/server.properties \
    > "$LOG_DIR/kafka-native.log" 2>&1 &
  echo "kafka STARTED"
else
  echo "kafka RUNNING"
fi

echo "[3/4] api (9902)"
GS_PASS='OpenGauss@123'
if ! pgrep -f 'pro-business-api-1.0.jar' >/dev/null; then
  cd "$ROOT_A"
  nohup env SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_PASSWORD="$GS_PASS" \
    java -Xms256m -Xmx768m -Dserver.port=9902 \
    -jar pro-business-api/target/pro-business-api-1.0.jar \
    > "$ROOT_A/runtime-logs/api-local.log" 2>&1 &
  echo "api STARTED pid=$!"
else
  echo "api RUNNING"
fi

echo "[4/4] backend (9989)"
if ! pgrep -f 'ruoyi-admin.jar' >/dev/null; then
  cd "$ROOT_B"
  nohup env EXPORT_DOWNLOAD_SECRET='local-test-download-secret-0123456789abcdef' \
    SPRING_DATASOURCE_DRUID_MASTER_PASSWORD='root' \
    SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_PASSWORD="$GS_PASS" \
    java -Xms256m -Xmx768m -Dserver.port=9989 -Dspring.main.allow-circular-references=true \
    -jar ruoyi-admin/target/ruoyi-admin.jar \
    > "$LOG_DIR/backend-local.log" 2>&1 &
  echo "backend STARTED pid=$!"
else
  echo "backend RUNNING"
fi

echo "[done] 服务已后台启动，用 quick-check.sh 验证"
