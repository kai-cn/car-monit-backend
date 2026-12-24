#!/usr/bin/env bash
# @description 执行全量迁移并落日志，最后打印错误与摘要
set -uo pipefail
DIR=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration
LOG=/srv/pg-migrate/migrate.log
bash "$DIR/run-migrate.sh" all > "$LOG" 2>&1
RC=$?
echo "rc=$RC  log=$LOG"
echo "== 错误行 =="
grep -nE "ERROR|失败|Traceback|Error" "$LOG" || echo "(无)"
echo "== 尾部摘要 =="
grep -nE "装载到 PG|序列|索引|视图|已生成|DDL 执行" "$LOG" || true
