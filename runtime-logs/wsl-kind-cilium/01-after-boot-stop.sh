#!/usr/bin/env bash
# @description WSL 重启后核对内存是否生效，并临时停止与后续实验无关的内存大户服务
# @author Tencent Hunyuan Hy
# @date 2026-12-31 23:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/01-after-boot-stop.sh
# @dependencies wsl 内 docker、systemctl
set -u
echo "== memory after 12GB config =="
free -h
echo
echo "== temporarily stop heavy services (lab only) =="
# car-monit Java 服务与 ES/Kafka 会在 WSL 启动后自动拉起，实验中先停掉腾出内存
systemctl stop car-monit-api car-monit-backend 2>&1 || true
docker stop es9 kafka4.4 2>&1 || true
echo
echo "== services after stop =="
systemctl is-active car-monit-api car-monit-backend docker 2>&1
docker ps --format '{{.Names}} | {{.Status}} | {{.Ports}}'
echo
free -h
