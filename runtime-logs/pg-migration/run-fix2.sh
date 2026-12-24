#!/usr/bin/env bash
# @description 运行第二轮方言修正脚本（需要 PG 元数据）
set -euo pipefail
set -a
# shellcheck disable=SC1091
source /srv/compose/wsl-services/.env
set +a
export PGPASSWORD="${PG18_PASSWORD:?}"
exec python3 /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration/pg-dialect-fix2.py "$@"
