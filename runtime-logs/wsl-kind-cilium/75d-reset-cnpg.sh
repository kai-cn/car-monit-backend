#!/usr/bin/env bash
# @description 修复 local-path helper 镜像到全部节点，重建 CNPG 集群（清理半成品 PVC/Pod）并轮询就绪
# @author Tencent Hunyuan Hy
# @date 2027-01-01 12:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75d-reset-cnpg.sh
set -u
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "== ensure helper image on all nodes =="
IMG=docker.io/kindest/local-path-helper:v20241212-8ac705d0
docker image inspect "$IMG" >/dev/null 2>&1 || docker tag docker.1ms.run/kindest/local-path-helper:v20241212-8ac705d0 "$IMG" 2>/dev/null || true
kind load docker-image --name cilium-lab "$IMG" 2>&1 | tail -2
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n helper="; docker exec "$n" crictl images 2>/dev/null | grep -c local-path-helper
done

echo
echo "== reset half-built CNPG cluster =="
kubectl --context "$CTX" -n car-monit delete cluster car-monit-pg-ha --wait=false >/dev/null 2>&1 || true
sleep 3
kubectl --context "$CTX" -n car-monit delete pods -l cnpg.io/cluster=car-monit-pg-ha --force --grace-period=0 >/dev/null 2>&1 || true
kubectl --context "$CTX" -n car-monit delete pvc -l cnpg.io/cluster=car-monit-pg-ha --force --grace-period=0 >/dev/null 2>&1 || true
kubectl --context "$CTX" -n car-monit delete pvc car-monit-pg-ha-1 --ignore-not-found --force --grace-period=0 >/dev/null 2>&1 || true
kubectl --context "$CTX" -n local-path-storage delete pod --all --force --grace-period=0 >/dev/null 2>&1 || true
sleep 2

echo
echo "== re-apply CNPG cluster =="
kubectl --context "$CTX" apply -f "$BASE/k8s/70-cnpg.yaml"

for i in $(seq 1 24); do
  pvc=$(kubectl --context "$CTX" -n car-monit get pvc 2>/dev/null | grep -c pg-ha)
  phase=$(kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o jsonpath='{.status.phase}' 2>/dev/null)
  ready=$(kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers 2>/dev/null | grep -c '1/1.*Running')
  echo "[$i] pvc_count=$pvc cluster=$phase ready=$ready"
  [ "$phase" = "Cluster in healthy state" ] && [ "$ready" = "2" ] && break
  sleep 10
done
kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o wide 2>/dev/null
kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>/dev/null
kubectl --context "$CTX" -n car-monit get pvc 2>/dev/null | grep -E 'pg-ha|NAME'
free -h | head -2
