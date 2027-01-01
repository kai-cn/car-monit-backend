#!/usr/bin/env bash
# @description 快速检查 helper 镜像在宿主与三节点的存在情况与 helper pod 事件
# @author Tencent Hunyuan Hy
# @date 2027-01-01 12:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75f-check-helper-now.sh
set -u
echo "== host =="
docker images --format '{{.Repository}}:{{.Tag}}' | grep -i local-path-helper || echo "host: none"
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n helper="; docker exec "$n" crictl images 2>/dev/null | grep -c local-path-helper
done
echo "== helper pod =="
kubectl --context kind-cilium-lab -n local-path-storage get pods -o wide --no-headers 2>/dev/null
HP=$(kubectl --context kind-cilium-lab -n local-path-storage get pods --no-headers 2>/dev/null | grep helper | awk '{print $1}' | head -1)
[ -n "$HP" ] && kubectl --context kind-cilium-lab -n local-path-storage describe pod "$HP" 2>/dev/null | grep -A6 '^Events:'
echo "== pg-ha pvc/pod =="
kubectl --context kind-cilium-lab -n car-monit get pvc 2>/dev/null | grep -E 'pg-ha|NAME'
kubectl --context kind-cilium-lab -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>/dev/null
