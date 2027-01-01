#!/usr/bin/env bash
# @description 查看遗留 WSL 宿主 java 服务重启循环的直接证据（应用日志尾部与失败原因）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 19:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/96-legacy-service-logs.sh
set -u
echo "===== backend log tail (last 25 non-empty lines) ====="
tail -n 400 /srv/car-monit/logs/backend/backend-prod.log 2>/dev/null | grep -vE '^\s*$' | tail -25

echo
echo "===== api log tail (last 25 non-empty lines) ====="
tail -n 400 /srv/car-monit/logs/api/api-prod.log 2>/dev/null | grep -vE '^\s*$' | tail -25

echo
echo "===== log file mtimes & sizes ====="
ls -lh --time-style=long-iso /srv/car-monit/logs/backend/backend-prod.log /srv/car-monit/logs/api/api-prod.log 2>/dev/null
