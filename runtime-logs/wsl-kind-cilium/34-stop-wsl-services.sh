#!/usr/bin/env bash
# @description 按任务要求先全停止 WSL 内 car-monit 相关 systemd 单元与 docker-compose 服务（不影响 kind 节点容器）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 03:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/34-stop-wsl-services.sh
# @dependencies WSL systemd、docker compose
set -u
echo "== stop systemd units =="
sudo systemctl stop car-monit-api car-monit-backend front-new-ha-vip-proxy 2>&1 || true
systemctl is-active car-monit-api car-monit-backend front-new-ha-vip-proxy 2>&1 || true

echo
echo "== stop docker-compose projects =="
docker compose -p front-new-ha -f /srv/front-new-ha/docker-compose.yml stop 2>&1 | tail -5
docker compose -p wsl-services -f /srv/compose/wsl-services/docker-compose.yml stop 2>&1 | tail -8

echo
echo "== remaining non-kind containers =="
docker ps --format '{{.Names}} | {{.Status}}' | grep -v '^cilium-lab' || echo "(none besides kind nodes)"
echo
free -h
