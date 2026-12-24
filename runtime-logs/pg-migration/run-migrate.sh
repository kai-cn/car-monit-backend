#!/usr/bin/env bash
# @description 执行 MySQL carmonitdb -> PG traffic.carmonit 迁移（phase 由参数指定）
set -uo pipefail
set -a
# shellcheck disable=SC1091
source /srv/compose/wsl-services/.env
set +a
export PGPASSWORD="${PG18_PASSWORD:?}"
python3 /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration/migrate.py --phase "${1:-all}"
