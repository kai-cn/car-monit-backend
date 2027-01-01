#!/usr/bin/env bash
# @description 修复切换中副本数被重置为 2 与 worker2 缺应用镜像导致的 Pod 卡 Pulling：缩回 1 副本、把 car-monit 镜像 kind load 到三节点、清理卡死 Pod
# @author Tencent Hunyuan Hy
# @date 2027-01-01 16:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/83-fix-replicas-load-images.sh
# @dependencies 宿主 docker 存在 car-monit/* 镜像（jib 构建产物）
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. host images ====="
docker images 2>/dev/null | grep -E '^car-monit/' || echo "none"

echo
echo "===== 2. node images (car-monit) ====="
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo "--- $n"
  docker exec "$n" crictl images 2>/dev/null | grep 'car-monit/' || echo "(none)"
done

echo
echo "===== 3. scale api/backend to 1 ====="
kubectl --context "$CTX" -n "$NS" scale deploy car-monit-api car-monit-backend --replicas=1 2>&1

echo
echo "===== 4. kind load car-monit images to all nodes ====="
for img in $(docker images --format '{{.Repository}}:{{.Tag}}' 2>/dev/null | grep '^car-monit/' | grep -v 'pg-opt3\|flink-simulator'); do
  echo ">>> load $img"
  kind load docker-image "$img" --name cilium-lab 2>&1 | tail -2
done

echo
echo "===== 5. delete stuck pods (ContainerCreating/Terminating on worker2) ====="
for p in $(kubectl --context "$CTX" -n "$NS" get pods --no-headers 2>/dev/null | grep -E 'ContainerCreating|Terminating' | awk '{print $1}'); do
  echo "force delete $p"
  kubectl --context "$CTX" -n "$NS" delete pod "$p" --force --grace-period=0 2>&1
done

sleep 8
echo
echo "===== 6. pods after cleanup ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1

echo
echo "===== 7. endpoints & cluster ====="
kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o wide 2>&1
for s in car-monit-pg-ha-rw car-monit-pg-ha-ro; do
  echo -n "$s -> "
  kubectl --context "$CTX" -n "$NS" get endpoints "$s" -o jsonpath='{range .subsets[*]}{range .addresses[*]}{.ip}:{.targetRef.name}{" "}{end}{end}{"\n"}' 2>&1
done
