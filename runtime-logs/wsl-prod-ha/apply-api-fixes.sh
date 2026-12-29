#!/usr/bin/env bash
# @description 修复 WSL 生产 api 连接 cmt-pg18 的两个缺口：
#              1) 补齐 jl_data01.kafka_message_record 表（API 定时重试任务查询该表，Postgres 语法建表）；
#              2) 在 /srv/env/wsl-prod.env 注入 plate_color 字典所需的 MySQL 只读凭据（读取 carmonitdb 码表）。
#              随后重启 car-monit-api 并验证内部端点令牌与字典加载。
# @author Tencent Hunyuan Hy
# @date 2026-12-22 11:40:00
set -euo pipefail
ENV_FILE=/srv/env/wsl-prod.env
COMPOSE_ENV=/srv/compose/wsl-services/.env

echo "[1/3] 创建 jl_data01.kafka_message_record"
docker exec -i cmt-pg18 psql -U postgres -d traffic <<'SQL'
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

echo "[2/3] 注入 plate_color 字典 MySQL 凭据"
set -a
# shellcheck disable=SC1090
source "$COMPOSE_ENV"
set +a
MYSQL_ROOT_PASSWORD="${MYSQL_ROOT_PASSWORD:-$(docker inspect mysql8.0 --format '{{range .Config.Env}}{{println .}}{{end}}' | sed -n 's/^MYSQL_ROOT_PASSWORD=//p')}"
if ! grep -q '^CARMONIT_MYSQL_USERNAME=' "$ENV_FILE"; then
  {
    echo "CARMONIT_MYSQL_USERNAME=root"
    echo "CARMONIT_MYSQL_PASSWORD=${MYSQL_ROOT_PASSWORD}"
  } >> "$ENV_FILE"
fi
chmod 600 "$ENV_FILE"

echo "[3/3] 重启 api 并探测"
sudo systemctl restart car-monit-api.service
sleep 25
systemctl is-active car-monit-api.service
TOKEN="$(sed -n 's/^TRAFFIC_INTERNAL_TOKEN=//p' "$ENV_FILE")"
curl -sS -m 8 -H "X-Internal-Token: $TOKEN" -w '\nHTTP=%{http_code}\n' http://127.0.0.1:9902/api/v3/export/capabilities | head -c 800; echo
sleep 5
echo "recent plate_color errors:"
grep -a 'plate_color 字典加载失败' /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log | tail -3 | cut -c1-200 || true
echo "recent kafka_message_record errors:"
grep -a 'kafka_message_record' /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log | tail -3 | cut -c1-200 || true
