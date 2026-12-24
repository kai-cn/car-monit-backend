#!/usr/bin/env bash
# @description 执行参数类型风险扫描（字符列 vs 数值型 Java 参数）
set -uo pipefail
DIR=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration
python3 "$DIR/pg-param-type-check.py"
