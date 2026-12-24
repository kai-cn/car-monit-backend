#!/usr/bin/env bash
# @description 运行迁移探测（导出 PG 密码环境变量后执行 probe.py）
set -uo pipefail
set -a
# shellcheck disable=SC1091
source /srv/compose/wsl-services/.env
set +a
export PGPASSWORD="${PG18_PASSWORD:?}"
export PGHOST=127.0.0.1 PGPORT=5433 PGUSER=postgres
python3 /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration/probe.py
