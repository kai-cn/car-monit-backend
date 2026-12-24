#!/usr/bin/env bash
# @description 执行迁移校验并落日志
set -uo pipefail
DIR=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration
set -a
# shellcheck disable=SC1091
source /srv/compose/wsl-services/.env
set +a
export PGPASSWORD="${PG18_PASSWORD:?}"
LOG=/srv/pg-migrate/verify.log
python3 "$DIR/verify.py" > "$LOG" 2>&1
echo "rc=$?"
cat "$LOG"
