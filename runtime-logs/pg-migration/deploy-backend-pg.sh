#!/usr/bin/env bash
# @description 把 backend 切到 PG（traffic.carmonit）：更新运行期环境文件 + 替换 jar + 重启 systemd 服务
#              MySQL 原库保持只读不动；首次执行会把旧环境文件备份为 /srv/env/wsl-prod.env.mysql.bak（600）
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration/deploy-backend-pg.sh
# @sideEffect 修改 /srv/env/wsl-prod.env、覆盖 /mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/target/ruoyi-admin.jar、重启 car-monit-backend
set -euo pipefail
SRC_JAR=/mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/target/ruoyi-admin.jar
DEPLOY_ROOT=/mnt/d/work/IdeaProjects/car-monit-backend-new
DST_JAR=$DEPLOY_ROOT/ruoyi-admin/target/ruoyi-admin.jar
ENV_FILE=/srv/env/wsl-prod.env
BACKUP=$ENV_FILE.mysql.bak
PG_URL='jdbc:postgresql://127.0.0.1:5433/traffic?currentSchema=carmonit&stringtype=unspecified&ApplicationName=carmonit-backend'

[ -f "$SRC_JAR" ] || { echo "缺少 jar: $SRC_JAR" >&2; exit 1; }

set -a
# shellcheck disable=SC1091
source /srv/compose/wsl-services/.env
set +a
[ -n "${PG18_PASSWORD:-}" ] || { echo "无法读取 PG18_PASSWORD" >&2; exit 1; }

# 1. 备份一次旧的（MySQL）环境文件，便于回滚
if [ ! -f "$BACKUP" ]; then
  sudo cp "$ENV_FILE" "$BACKUP"
  sudo chmod 600 "$BACKUP"
  echo "已备份旧环境文件: $BACKUP"
fi

# 2. 替换主库连接为 PG（其余密钥保持不变）
tmp=$(mktemp)
grep -vE '^SPRING_DATASOURCE_DRUID_MASTER_(URL|USERNAME|PASSWORD)=' "$ENV_FILE" > "$tmp"
{
  echo "SPRING_DATASOURCE_DRUID_MASTER_URL=$PG_URL"
  echo "SPRING_DATASOURCE_DRUID_MASTER_USERNAME=postgres"
  echo "SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=$PG18_PASSWORD"
} >> "$tmp"
sudo cp "$tmp" "$ENV_FILE"
sudo chmod 600 "$ENV_FILE"
rm -f "$tmp"

# 3. 替换 jar 并重启
cp "$SRC_JAR" "$DST_JAR"
sudo systemctl restart car-monit-backend.service
echo "已重启 car-monit-backend（$(systemctl is-active car-monit-backend)）"
