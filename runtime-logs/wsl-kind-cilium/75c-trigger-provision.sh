#!/usr/bin/env bash
# @description 确认 helper 镜像三节点就绪 + 重启 provisioner 重试 + 轮询 CNPG
# @author Tencent Hunyuan Hy
# @date 2027-01-01 12:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75c-trigger-provision.sh
set -u
CTX=kind-cilium-lab
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n helper_images="
  docker exec "$n" crictl images 2>/dev/null | grep -c local-path-helper
done
kubectl --context "$CTX" -n local-path-storage delete pod -l app=local-path-provisioner --force --grace-period=0 >/dev/null 2>&1 || true
sleep 8
kubectl --context "$CTX" -n car-monit delete pvc car-monit-pg-ha-1 --ignore-not-found >/dev/null 2>&1 || true
sleep 3
for i in 1 2 3 4 5 6 7 8; do
  pvc=$(kubectl --context "$CTX" -n car-monit get pvc car-monit-pg-ha-1 -o jsonpath='{.status.phase}' 2>/dev/null)
  phase=$(kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o jsonpath='{.status.phase}' 2>/dev/null)
  ready=$(kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers 2>/dev/null | grep -c '1/1.*Running')
  echo "[$i] pvc=$pvc cluster=$phase ready=$ready"
  [ "$phase" = "Cluster in healthy state" ] && break
  sleep 10
done
kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>/dev/null
kubectl --context "$CTX" -n car-monit get pvc 2>/dev/null | grep -E 'pg-ha|NAME'
kubectl --context "$CTX" -n local-path-storage get pods --no-headers 2>/dev/null | head -4
