#!/usr/bin/env bash
# @description 在 WSL 内以 systemd 服务方式启动 car-monit-api(9902) 与 car-monit-backend(9989)。
#              api 使用 docs/unified-lakehouse-v1 分支（Boot 4.1.2 / JDK 21）；
#              backend 使用 master 分支（Spring Boot 4.1.2 / JDK 21），统一使用 JDK 21 构建与运行；
#              两侧主数据源均指向 cmt-pg18（127.0.0.1:5433/traffic；backend schema=carmonit）。
#              源码唯一事实来源为 Windows 仓库（/mnt/d/work/IdeaProjects），但运行期 jar 与日志统一
#              部署到 WSL ext4 本地 /srv/car-monit/{runtime,logs}，避免 /mnt/d 9p 挂载的随机/小文件 I/O 开销。
#              凭据不落仓库：从 /srv/compose/wsl-services/.env 与容器运行时读取，运行期密钥写入
#              /srv/env/wsl-prod.env（权限 600），首次生成后复用。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 13:20:00
# @usage bash start-services.sh [--restart]
# @dependencies systemd、docker、JDK 21、已构建的 ruoyi-admin.jar / pro-business-api-1.0.jar
# @sideEffect 创建 /srv/env/wsl-prod.env、部署 jar 到 /srv/car-monit/runtime、创建 systemd 单元并启动服务
set -euo pipefail

ROOT_B=/mnt/d/work/IdeaProjects/car-monit-backend-new
ROOT_A=/mnt/d/work/IdeaProjects/car-monit-api
ENV_FILE=/srv/env/wsl-prod.env
COMPOSE_ENV=/srv/compose/wsl-services/.env
API_JAR="$ROOT_A/pro-business-api/target/pro-business-api-1.0.jar"
BACKEND_JAR="$ROOT_B/ruoyi-admin/target/ruoyi-admin.jar"
RUNTIME_ROOT=/srv/car-monit/runtime
RUNTIME_API_JAR="$RUNTIME_ROOT/api/pro-business-api-1.0.jar"
RUNTIME_BACKEND_JAR="$RUNTIME_ROOT/backend/ruoyi-admin.jar"
LOG_ROOT=/srv/car-monit/logs
API_LOG="$LOG_ROOT/api/api-prod.log"
BACKEND_LOG="$LOG_ROOT/backend/backend-prod.log"
API_JAVA="/usr/lib/jvm/java-21/bin/java"
BACKEND_JAVA="/usr/lib/jvm/java-21/bin/java"
RESTART=0
[ "${1:-}" = "--restart" ] && RESTART=1

[ -f "$API_JAR" ] || { echo "缺少 api jar: $API_JAR" >&2; exit 1; }
[ -f "$BACKEND_JAR" ] || { echo "缺少 backend jar: $BACKEND_JAR" >&2; exit 1; }
docker ps --format '{{.Names}}' | grep -qx 'cmt-pg18' || { echo "cmt-pg18 未运行" >&2; exit 1; }
# NOTE: backend 已随 master 切到 PG18，不再要求 MySQL 8.0 运行；仅兼容旧 carmonitdb 码表的 env 生成需要其容器元数据。
command -v "$BACKEND_JAVA" >/dev/null 2>&1 || { echo "缺少 JDK 21: $BACKEND_JAVA" >&2; exit 1; }

# 从既有受控环境文件/容器元数据中解析依赖库密码，避免把口令写入仓库脚本或文档
set -a
# shellcheck disable=SC1090
source "$COMPOSE_ENV"
set +a
PG18_PASSWORD="${PG18_PASSWORD:-}"
PG18_DB="${PG18_DB:-traffic}"
[ -n "$PG18_PASSWORD" ] || { echo "无法从 $COMPOSE_ENV 读取 PG18_PASSWORD" >&2; exit 1; }
MYSQL_ROOT_PASSWORD="${MYSQL_ROOT_PASSWORD:-$(docker inspect mysql8.0 --format '{{range .Config.Env}}{{println .}}{{end}}' 2>/dev/null | sed -n 's/^MYSQL_ROOT_PASSWORD=//p' || true)}"
MYSQL_DATABASE="${MYSQL_DATABASE:-carmonitdb}"

sudo mkdir -p /srv/env /srv/car-monit/uploadPath \
  "$RUNTIME_ROOT/api" "$RUNTIME_ROOT/backend" "$LOG_ROOT/api" "$LOG_ROOT/backend" /srv/car-monit/build
sudo chown -R dev:dev /srv/car-monit/uploadPath "$RUNTIME_ROOT" "$LOG_ROOT" /srv/car-monit/build
# NOTE: /mnt/d 是 drvfs/9p（小文件写读比 ext4 慢 1~2 个数量级），运行期只从 WSL 本地 ext4 读取 jar/写日志。
install -m 0644 "$API_JAR" "$RUNTIME_API_JAR"
install -m 0644 "$BACKEND_JAR" "$RUNTIME_BACKEND_JAR"
# NOTE: carmonitdb 中 admin.avatar 指向 /profile/avatar/2025/12/04/blob_20251204100516A002.jpeg，
#       后端将 /profile/** 映射到 ruoyi.profile 根目录（URL 去掉 /profile 前缀），
#       WSL 上传目录为空会导致前端头像请求 404（控制台报错），这里补齐最小合法 JPEG 占位文件。
AVATAR_DIR=/srv/car-monit/uploadPath/avatar/2025/12/04
AVATAR_FILE=$AVATAR_DIR/blob_20251204100516A002.jpeg
if [ ! -f "$AVATAR_FILE" ]; then
  sudo mkdir -p "$AVATAR_DIR"
  printf '/9j/4AAQSkZJRgABAQEAYABgAAD/2wBDAAgGBgcGBQgHBwcJCQgKDBQNDAsLDBkSEw8UHRofHh0aHBwgJC4nICIsIxwcKDcpLDAxNDQ0Hyc5PTgyPC4zNDL/wAALCAABAAEBAREA/8QAFAABAAAAAAAAAAAAAAAAAAAACf/EABQQAQAAAAAAAAAAAAAAAAAAAAD/2gAIAQEAAD8AVN//2Q==' | base64 -d | sudo tee "$AVATAR_FILE" >/dev/null
  sudo chown dev:dev "$AVATAR_DIR" "$AVATAR_FILE"
fi

if [ ! -f "$ENV_FILE" ]; then
  JWT_SECRET="$(openssl rand -hex 32)"
  EXPORT_DOWNLOAD_SECRET="$(openssl rand -hex 32)"
  SUSPICIOUS_SYNC_SECRET="$(openssl rand -hex 32)"
  INTERNAL_TOKEN="$(openssl rand -hex 24)"
  cat > "$ENV_FILE" <<EOF
# WSL 生产部署运行期环境变量（权限 600，不得提交仓库）
JWT_SECRET=$JWT_SECRET
EXPORT_DOWNLOAD_SECRET=$EXPORT_DOWNLOAD_SECRET
SUSPICIOUS_SYNC_SECRET=$SUSPICIOUS_SYNC_SECRET
TRAFFIC_INTERNAL_TOKEN=$INTERNAL_TOKEN
TRAFFIC_API_INTERNAL_TOKEN=$INTERNAL_TOKEN
SPRING_DATASOURCE_DRUID_MASTER_URL=jdbc:postgresql://127.0.0.1:5433/${PG18_DB}?currentSchema=carmonit&stringtype=unspecified&ApplicationName=carmonit-backend
SPRING_DATASOURCE_DRUID_MASTER_USERNAME=postgres
SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=${PG18_PASSWORD}
SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_URL=jdbc:postgresql://127.0.0.1:5433/${PG18_DB}?currentSchema=jl_data01&characterEncoding=UTF-8&useUnicode=true&useSSL=false&serverTimezone=Asia/Shanghai
SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_USERNAME=postgres
SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_PASSWORD=${PG18_PASSWORD}
# api 侧 plate_color 车牌颜色字典读取既有 MySQL carmonitdb 码表（默认空凭据会导致定时加载报 Access denied）
CARMONIT_MYSQL_USERNAME=root
CARMONIT_MYSQL_PASSWORD=${MYSQL_ROOT_PASSWORD}
# cmt-pg18 jl_data01 存有 1 亿行历史抓拍，禁止启动时全量同步到 Kafka（否则瞬间打满 Redis/MQ/CPU）
SYNC_FULL_SYNC_ENABLED=false
# backend master 仅携带 X-Internal-Token 调 api，未接入 Portal JWKS/用户 JWT 桥；
# 关闭 api 的 /base/** Portal 令牌校验，内部 /api/v3/** 仍由 X-Internal-Token 守卫。
TRAFFIC_AUTH_ENABLED=false
EOF
  chmod 600 "$ENV_FILE"
  echo "已生成 $ENV_FILE（chmod 600）"
else
  echo "复用已存在 $ENV_FILE"
fi
# 对已存在的 env 文件补齐必要开关/凭据（幂等）
grep -q '^SYNC_FULL_SYNC_ENABLED=' "$ENV_FILE" || echo 'SYNC_FULL_SYNC_ENABLED=false' >> "$ENV_FILE"
grep -q '^TRAFFIC_AUTH_ENABLED=' "$ENV_FILE" || echo 'TRAFFIC_AUTH_ENABLED=false' >> "$ENV_FILE"
if ! grep -q '^CARMONIT_MYSQL_USERNAME=' "$ENV_FILE"; then
  {
    echo "CARMONIT_MYSQL_USERNAME=root"
    echo "CARMONIT_MYSQL_PASSWORD=${MYSQL_ROOT_PASSWORD}"
  } >> "$ENV_FILE"
fi
chmod 600 "$ENV_FILE"

# NOTE: api 的 KafkaProducerService 定时重试任务查询 jl_data01.kafka_message_record，
#       迁移到 cmt-pg18 时该表缺失会持续报 PSQLException，这里按 Postgres 语法幂等建表。
docker exec -i cmt-pg18 psql -U postgres -d "$PG18_DB" >/dev/null <<'SQL'
CREATE TABLE IF NOT EXISTS jl_data01.kafka_message_record (
    id varchar(64) PRIMARY KEY,
    data_id varchar(64) NOT NULL,
    topic varchar(255) NOT NULL,
    message_json text NOT NULL,
    status integer DEFAULT 0,
    retry_count integer DEFAULT 0,
    create_time timestamp DEFAULT CURRENT_TIMESTAMP,
    send_time timestamp NULL,
    error_msg text NULL
);
CREATE INDEX IF NOT EXISTS idx_kafka_message_record_status ON jl_data01.kafka_message_record(status);
CREATE INDEX IF NOT EXISTS idx_kafka_message_record_data_id ON jl_data01.kafka_message_record(data_id);
CREATE INDEX IF NOT EXISTS idx_kafka_message_record_create_time ON jl_data01.kafka_message_record(create_time);
SQL

sudo tee /etc/systemd/system/car-monit-api.service >/dev/null <<EOF
[Unit]
Description=car-monit-api WSL production (cmt-pg18 datasource)
After=network-online.target docker.service
Requires=docker.service

[Service]
Type=simple
User=dev
WorkingDirectory=/srv/car-monit
EnvironmentFile=$ENV_FILE
# NOTE: 以下覆盖均为规避既有调度缺陷，不改业务源码：
#   sync.full-sync-enabled=false      禁止启动时全量扫描 jl_data01 1 亿行灌 Kafka
#   sync.incremental-sync-interval=86400000 增量同步首次查询后休眠 24 小时（默认 60s 会反复扫 1 亿行）
#   detection.interval-minutes=1800   fixedRateString 实际按毫秒拼接，默认 30 会被当成 30s，这里设为 30 分钟
ExecStart=$API_JAVA -Xms256m -Xmx768m -Dserver.port=9902 -Duser.timezone=Asia/Shanghai -DLOG_HOME=$LOG_ROOT/api -Dsync.full-sync-enabled=false -Dsync.incremental-sync-interval=86400000 -Ddetection.interval-minutes=1800 -jar $RUNTIME_API_JAR
SuccessExitStatus=143
Restart=on-failure
RestartSec=5
StandardOutput=append:$API_LOG
StandardError=append:$API_LOG

[Install]
WantedBy=multi-user.target
EOF

sudo tee /etc/systemd/system/car-monit-backend.service >/dev/null <<EOF
[Unit]
Description=car-monit-backend WSL production
After=network-online.target docker.service
Requires=docker.service

[Service]
Type=simple
User=dev
WorkingDirectory=/srv/car-monit
EnvironmentFile=$ENV_FILE
ExecStart=$BACKEND_JAVA -Xms256m -Xmx768m -Dserver.port=9989 -Duser.timezone=Asia/Shanghai -Druoyi.profile=/srv/car-monit/uploadPath -jar $RUNTIME_BACKEND_JAR
SuccessExitStatus=143
Restart=on-failure
RestartSec=5
StandardOutput=append:$BACKEND_LOG
StandardError=append:$BACKEND_LOG

[Install]
WantedBy=multi-user.target
EOF

sudo systemctl daemon-reload
sudo systemctl enable car-monit-api.service car-monit-backend.service >/dev/null 2>&1 || true
if [ "$RESTART" = "1" ]; then
  sudo systemctl restart car-monit-api.service car-monit-backend.service
else
  sudo systemctl start car-monit-api.service car-monit-backend.service
fi
sleep 2
systemctl is-active car-monit-api.service car-monit-backend.service || true
