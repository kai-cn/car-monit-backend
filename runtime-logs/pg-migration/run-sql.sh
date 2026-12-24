#!/usr/bin/env bash
# @description 用宿主侧 PG 客户端执行 SQL 文件（traffic 库，schema carmonit）
set -uo pipefail
set -a
# shellcheck disable=SC1091
source /srv/compose/wsl-services/.env
set +a
export PGPASSWORD="${PG18_PASSWORD:?}"
exec psql -h 127.0.0.1 -p 5433 -U postgres -d traffic -X -v ON_ERROR_STOP=1 -f "$1"
