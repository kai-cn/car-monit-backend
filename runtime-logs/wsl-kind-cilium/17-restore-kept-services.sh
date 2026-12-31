#!/usr/bin/env bash
# @description 查明 23:34-23:35 原有容器被停止的原因，并恢复保留运行的 pg18/redis/nginx
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:18:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/17-restore-kept-services.sh
# @dependencies docker
set -u
echo "== dockerd journal around stop time =="
sudo journalctl -u docker --no-pager --since "2026-12-31 23:33:00" --until "2026-12-31 23:37:00" 2>&1 | tail -20
echo
echo "== restart kept services =="
docker start cmt-pg18 redis-single front-new-nginx-ha1 front-new-nginx-ha2
sleep 4
docker ps --format '{{.Names}} | {{.Status}}'
free -h
