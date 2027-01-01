#!/usr/bin/env bash
# @description 短轮询 CNPG PVC/集群就绪
# @author Tencent Hunyuan Hy
# @date 2027-01-01 11:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75b-poll-cnpg.sh
set -u
CTX=kind-cilium-lab
for i in 1 2 3 4 5 6; do
  pvc=$(kubectl --context "$CTX" -n car-monit get pvc car-monit-pg-ha-1 -o jsonpath='{.status.phase}' 2>/dev/null)
  phase=$(kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o jsonpath='{.status.phase}' 2>/dev/null)
  ready=$(kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers 2>/dev/null | grep -c '1/1.*Running')
  echo "[$i] pvc=$pvc cluster=$phase ready=$ready"
  [ "$phase" = "Cluster in healthy state" ] && break
  sleep 8
done
kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>/dev/null
kubectl --context "$CTX" -n local-path-storage get pods --no-headers 2>/dev/null | head -3
