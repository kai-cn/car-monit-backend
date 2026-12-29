#!/usr/bin/env bash
# @description 打印 backend 生产日志中指定时间点之后的 ERROR 上下文（默认 17:51 之后）
set -uo pipefail
LOG=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-prod.log
SINCE=${1:-17:51}
awk -v since="$SINCE" '
  {
    ts = substr($1, 1, 5)
    if (ts ~ /^[0-9][0-9]:[0-9][0-9]$/ && ts >= since) active = 1
    if (active && /ERROR|PSQLException|### Cause/) print NR": "$0
  }' "$LOG" | tail -n 25
