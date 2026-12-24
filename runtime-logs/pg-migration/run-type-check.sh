#!/usr/bin/env bash
# @description 以 traffic.carmonit 元数据运行列类型一致性扫描
set -euo pipefail
set -a
# shellcheck disable=SC1091
source /srv/compose/wsl-services/.env
set +a
export PGPASSWORD="${PG18_PASSWORD:?}"
exec python3 /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration/pg-type-check.py
