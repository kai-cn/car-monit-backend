#!/usr/bin/env bash
# @description 检查 CNPG 实例镜像缺失导致的拉取阻塞：宿主本地镜像、Pod 拉取事件
# @author Tencent Hunyuan Hy
# @date 2027-01-01 13:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75m-check-pg-image.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== pod events (last) ====="
kubectl --context "$CTX" -n "$NS" describe pod car-monit-pg-ha-1 2>&1 | sed -n '/Events:/,$p' | tail -20

echo
echo "===== host docker images (postgres/cnpg) ====="
docker images 2>/dev/null | grep -Ei 'postgres|cloudnative|cnpg' || echo "none"

echo
echo "===== host docker ps ====="
docker ps --format '{{.Names}} {{.Image}}' 2>/dev/null | head -20

echo
echo "===== cluster status yaml (brief) ====="
kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='phase={.status.phase}{"\n"}instances={.status.instances}{"\n"}readyInstances={.status.readyInstances}{"\n"}' 2>&1
