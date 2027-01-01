#!/usr/bin/env bash
# @description 诊断切回 Cluster 模式后 CLUSTERDOWN：查看各节点 cluster_state/known_nodes/nodes.conf IP 与新 Pod IP 是否不一致
# @author Tencent Hunyuan Hy
# @date 2027-01-02 03:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/135-diag-cluster-down.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
for i in 0 1 2 3 4 5; do
  p=redis-cluster-$i
  ip=$(kubectl --context "$CTX" -n "$NS" get pod "$p" -o jsonpath='{.status.podIP}' 2>/dev/null)
  st=$(kubectl --context "$CTX" -n "$NS" exec "$p" -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER INFO' 2>/dev/null | tr -d '\r' | grep -E 'cluster_state|cluster_known_nodes|cluster_slots_assigned|cluster_slots_ok')
  echo "--- $p ip=$ip"
  echo "$st" | tr '\n' ' '; echo
  echo "  nodes line (self): $(kubectl --context "$CTX" -n "$NS" exec "$p" -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER NODES' 2>/dev/null | tr -d '\r' | grep myself | head -1)"
done
echo "--- backend crash reason (last errors) ---"
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-backend --tail=120 2>&1 | grep -aE 'ERROR|Exception|Caused by|CLUSTERDOWN|Redis' | tail -10
