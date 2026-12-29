#!/usr/bin/env bash
set -uo pipefail
LOG=/mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log
echo "=== snapshot flow query occurrences ==="
grep -a -n -B1 -A1 'FROM jl_data01.ods_rt_szdn_snapshot_flow_addcode' "$LOG" | tail -40 | sed 's/\x1b\[[0-9;]*m//g' | cut -c1-200
echo "=== count ==="
grep -a -c 'FROM jl_data01.ods_rt_szdn_snapshot_flow_addcode' "$LOG" || true
