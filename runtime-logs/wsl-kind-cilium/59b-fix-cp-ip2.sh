#!/usr/bin/env bash
# @description 释放 172.19.0.4（worker2）→ 重新分配：cp=.4 / worker=.3 / worker2=.2
# @author Tencent Hunyuan Hy
# @date 2027-01-01 08:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/59b-fix-cp-ip2.sh
set -euo pipefail
docker stop cilium-lab-worker2 >/dev/null
docker network disconnect kind cilium-lab-worker2 || true
docker network disconnect kind cilium-lab-control-plane || true
docker network connect --ip 172.19.0.4 kind cilium-lab-control-plane
docker network connect --ip 172.19.0.2 kind cilium-lab-worker2
docker start cilium-lab-worker2 >/dev/null
sleep 3
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n ip="
  docker inspect -f '{{(index .NetworkSettings.Networks "kind").IPAddress}}' "$n"
done
docker update --restart unless-stopped cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2 >/dev/null
