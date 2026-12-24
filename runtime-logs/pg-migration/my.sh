#!/usr/bin/env bash
# @description 通用查询执行器：my.sh <sql文件> 在 MySQL carmonitdb 上执行；pg.sh <sql文件> 在 PG traffic 上执行。
#              统一走文件传参，规避 PowerShell -> wsl 的引号转义问题。
set -uo pipefail
MODE="${0##*/}"
SQL_FILE="${1:?用法: $MODE <sql文件>}"
if [ "$MODE" = "my.sh" ]; then
  PW=$(docker inspect mysql8.0 --format '{{range .Config.Env}}{{println .}}{{end}}' | sed -n 's/^MYSQL_ROOT_PASSWORD=//p')
  docker exec -i -e MYSQL_PWD="$PW" mysql8.0 mysql -uroot --default-character-set=utf8mb4 carmonitdb < "$SQL_FILE"
else
  set -a
  # shellcheck disable=SC1091
  source /srv/compose/wsl-services/.env
  set +a
  PGPASSWORD="${PG18_PASSWORD:?}" psql -h 127.0.0.1 -p 5433 -U postgres -d traffic -X -v ON_ERROR_STOP=1 < "$SQL_FILE"
fi
