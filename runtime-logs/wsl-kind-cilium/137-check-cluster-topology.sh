#!/usr/bin/env bash
# @description 检查修复后 Cluster 拓扑健康（每节点 cluster_state、slots_ok、master/slave 分布、节点自述与全局视图一致性）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 03:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/137-check-cluster-topology.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
echo "===== per node state ====="
for i in 0 1 2 3 4 5; do
  p=redis-cluster-$i
  echo "--- $p ip=$(kubectl --context "$CTX" -n "$NS" get pod $p -o jsonpath='{.status.podIP}')"
  kubectl --context "$CTX" -n "$NS" exec "$p" -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER INFO' 2>/dev/null | tr -d '\r' | grep -E 'cluster_state:|cluster_slots_ok:|cluster_slots_pfail:|cluster_known_nodes:' | tr '\n' ' '; echo
  kubectl --context "$CTX" -n "$NS" exec "$p" -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER NODES' 2>/dev/null | tr -d '\r' | grep myself
done
echo "===== view from node0 full ====="
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER NODES' 2>/dev/null | tr -d '\r' | awk '{print $2, $3, $4, $9, $10, $11}'
echo "===== slot coverage (cluster-0 CLUSTER SLOTS count) ====="
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER SLOTS | wc -l' 2>/dev/null | tr -d '\r'
