#!/usr/bin/env bash
# @description 应用修正后的 CNPG 集群并等待健康（2 实例）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 11:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/74c-cnpg-apply.sh
set -u
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
kubectl --context "$CTX" apply -f "$BASE/k8s/70-cnpg.yaml"
deadline=$((SECONDS+600))
while [ $SECONDS -lt $deadline ]; do
  phase=$(kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o jsonpath='{.status.phase}' 2>/dev/null || echo "")
  ready=$(kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers 2>/dev/null | grep -c '1/1.*Running')
  echo "  phase=$phase ready=$ready"
  if [ "$phase" = "Cluster in healthy state" ] && [ "$ready" = "2" ]; then break; fi
  sleep 15
done
kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o wide
kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide
kubectl --context "$CTX" -n car-monit get svc | grep pg-ha
free -h | head -2
