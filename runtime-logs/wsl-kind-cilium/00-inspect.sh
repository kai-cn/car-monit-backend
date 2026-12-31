#!/usr/bin/env bash
# @description 探测当前 WSL 内运行中容器、重启策略与 car-monit systemd 服务状态（只读）
# @author Tencent Hunyuan Hy
# @date 2026-12-31 23:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/00-inspect.sh
# @dependencies wsl 内 docker、systemctl
set -u
echo "== running containers =="
docker ps --format '{{.Names}}|{{.Status}}|restart=' | while IFS='|' read -r name status _rest; do
  pol=$(docker inspect -f '{{.HostConfig.RestartPolicy.Name}}' "$name")
  echo "$name | $status | restart=$pol"
done
echo
echo "== all containers restart policy =="
for c in $(docker ps -aq); do
  docker inspect -f '{{.Name}} {{.State.Status}} restart={{.HostConfig.RestartPolicy.Name}}' "$c"
done
echo
echo "== car-monit units =="
systemctl is-active car-monit-api car-monit-backend docker 2>&1
free -h
