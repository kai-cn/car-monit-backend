#!/usr/bin/env bash
# @description WSL 重启后检查 Redis Cluster TLS 状态并按需执行 CLUSTER MEET 修复（复用 136 逻辑）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 22:15:00
set -u
CTX=kind-cilium-lab
NS=car-monit
for i in 0 1 2 3 4 5; do
  echo "=== redis-cluster-$i ==="
  kubectl --context "$CTX" -n "$NS" exec "redis-cluster-$i" -c redis -- sh -c \
    'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw CLUSTER INFO 2>/dev/null | grep -E "cluster_state|cluster_slots_assigned|cluster_known_nodes|cluster_size"' 2>/dev/null
done
echo "=== 136 repair script ==="
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/136-repair-cluster-meet.sh 2>&1 | tail -30
