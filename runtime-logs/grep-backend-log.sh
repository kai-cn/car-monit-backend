#!/usr/bin/env bash
# @description 从 backend 启动日志中过滤关键行（启动完成/异常/认证/数据源）。
# @author Tencent Hunyuan Hy
# @date 2026-12-16 16:19:00
# @usage bash runtime-logs/grep-backend-log.sh <日志文件>
# @dependencies grep、tail
set -uo pipefail
LOG="${1:-/tmp/bg-orig.log}"
echo "=== lines: $(wc -l < "$LOG") ==="
grep -niE 'started|failed|error|exception|druid|caching|public key|communicat|fatal|initializ|datasource|connect' "$LOG" | tail -60
