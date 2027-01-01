#!/usr/bin/env bash
# @description 删除 unrecoverable 的 CNPG 集群及残留资源后重新创建（local-path helper 已修复为 alpine）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 13:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75k-recreate-cnpg.sh
set -u
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
kubectl --context "$CTX" -n local-path-storage delete pod --all --force --grace-period=0 >/dev/null 2>&1 || true
kubectl --context "$CTX" -n car-monit delete cluster car-monit-pg-ha --wait=false >/dev/null 2>&1 || true
sleep 4
kubectl --context "$CTX" -n car-monit delete pods -l cnpg.io/cluster=car-monit-pg-ha --force --grace-period=0 >/dev/null 2>&1 || true
kubectl --context "$CTX" -n car-monit delete pvc -l cnpg.io/cluster=car-monit-pg-ha --force --grace-period=0 >/dev/null 2>&1 || true
kubectl --context "$CTX" -n car-monit delete pvc car-monit-pg-ha-1 car-monit-pg-ha-2 --ignore-not-found --force --grace-period=0 >/dev/null 2>&1 || true
sleep 3
echo "== ensure local-path configmap helper image =="
kubectl --context "$CTX" -n local-path-storage get cm local-path-config -o jsonpath='{.data.helperPod\.yaml}' | grep image
echo
echo "== apply cluster =="
kubectl --context "$CTX" apply -f "$BASE/k8s/70-cnpg.yaml"
for i in $(seq 1 24); do
  pvc=$(kubectl --context "$CTX" -n car-monit get pvc --no-headers 2>/dev/null | grep pg-ha | awk '{print $2}' | tr '\n' ',')
  phase=$(kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o jsonpath='{.status.phase}' 2>/dev/null)
  ready=$(kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers 2>/dev/null | grep -c '1/1.*Running')
  echo "[$i] pvc=[$pvc] cluster=$phase ready=$ready"
  [ "$phase" = "Cluster in healthy state" ] && [ "$ready" = "2" ] && break
  sleep 10
done
kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o wide 2>/dev/null
kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>/dev/null
kubectl --context "$CTX" -n car-monit get pvc 2>/dev/null | grep -E 'pg-ha|NAME'
kubectl --context "$CTX" -n local-path-storage get pods --no-headers 2>/dev/null | head -3
