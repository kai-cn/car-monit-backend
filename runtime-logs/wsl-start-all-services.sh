#!/usr/bin/env bash
# @description 在 WSL 内一次性启动本地全链路服务：有状态容器由 docker compose
#              固化编排统一管理，api(9902) 与 backend(9989) 两个 Java 服务后台启动。
#              脚本自身快速返回，避免长命令触发工具/WSL 会话终止。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 10:45:00（统一 JDK 21）
# @usage bash runtime-logs/wsl-start-all-services.sh
# @dependencies docker compose、JDK 21、已编译的 jar（ruoyi-admin.jar / pro-business-api-1.0.jar）
# @sideEffect 启动容器与后台 Java 进程；日志写入 runtime-logs/*-local.log
set -uo pipefail

ROOT_B="/mnt/d/work/IdeaProjects/car-monit-backend-new"
ROOT_A="/mnt/d/work/IdeaProjects/car-monit-api"
RUNTIME_ROOT="/srv/car-monit/runtime"
LOG_DIR="/srv/car-monit/logs"
COMPOSE_FILE="/srv/compose/wsl-services/docker-compose.yml"
JAVA21="/usr/lib/jvm/java-21/bin/java"
mkdir -p "$RUNTIME_ROOT/api" "$RUNTIME_ROOT/backend" "$LOG_DIR/api" "$LOG_DIR/backend"
install -m 0644 "$ROOT_A/pro-business-api/target/pro-business-api-1.0.jar" "$RUNTIME_ROOT/api/pro-business-api-1.0.jar"
install -m 0644 "$ROOT_B/ruoyi-admin/target/ruoyi-admin.jar" "$RUNTIME_ROOT/backend/ruoyi-admin.jar"

# 运行期凭据与数据源统一从受控 env 文件读取，避免硬编码过期口令
for envf in /srv/compose/wsl-services/.env /srv/env/wsl-prod.env; do
  if [ -f "$envf" ]; then
    set -a
    # shellcheck disable=SC1090
    source "$envf"
    set +a
  fi
done

echo "[1/4] 有状态容器（docker compose 固化镜像基线）"
docker compose -f "$COMPOSE_FILE" up -d

# legacy MySQL 8.0 不在固化基线内，默认不启动；需要时设 START_LEGACY_MYSQL=1。
# gauss3.0 会额外监听 5433（与 cmt-pg18 冲突），默认不启动。
if [ "${START_LEGACY_MYSQL:-0}" = "1" ]; then
  docker compose -f "$COMPOSE_FILE" --profile legacy start mysql8
fi

echo "[2/4] 原生中间件端口检查（Redis/Kafka 已由 compose 容器替代）"
for p in 6379 9092; do
  if (echo > /dev/tcp/127.0.0.1/$p) >/dev/null 2>&1; then
    echo "$p=OPEN"
  else
    echo "$p=closed"
  fi
done

echo "[3/4] api (9902)"
if ! pgrep -f 'pro-business-api-1.0.jar' >/dev/null; then
  cd /srv/car-monit
  nohup "$JAVA21" -Xms256m -Xmx768m -Dserver.port=9902 \
    -jar "$RUNTIME_ROOT/api/pro-business-api-1.0.jar" \
    > "$LOG_DIR/api/api-local.log" 2>&1 &
  echo "api STARTED pid=$!"
else
  echo "api RUNNING"
fi

echo "[4/4] backend (9989)"
if ! pgrep -f 'ruoyi-admin.jar' >/dev/null; then
  cd /srv/car-monit
  nohup "$JAVA21" -Xms256m -Xmx768m -Dserver.port=9989 -Druoyi.profile=/srv/car-monit/uploadPath \
    -jar "$RUNTIME_ROOT/backend/ruoyi-admin.jar" \
    > "$LOG_DIR/backend/backend-local.log" 2>&1 &
  echo "backend STARTED pid=$!"
else
  echo "backend RUNNING"
fi

echo "[done] 服务已后台启动，用 quick-check.sh 验证"
