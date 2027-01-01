#!/usr/bin/env bash
# @description Cluster 全停重启（Pod IP 变化）后的自动修复：全互为 CLUSTER MEET 更新节点地址并等待 cluster_state:ok
# @author Tencent Hunyuan Hy
# @date 2027-01-02 03:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/136-repair-cluster-meet.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. current pod IPs ====="
IPS=()
for i in 0 1 2 3 4 5; do
  ip=$(kubectl --context "$CTX" -n "$NS" get pod "redis-cluster-$i" -o jsonpath='{.status.podIP}' 2>/dev/null)
  IPS+=("$ip")
  echo "redis-cluster-$i -> $ip"
done

echo "===== 2. all-pairs CLUSTER MEET ====="
for i in 0 1 2 3 4 5; do
  for j in 0 1 2 3 4 5; do
    [ "$i" = "$j" ] && continue
    out=$(kubectl --context "$CTX" -n "$NS" exec "redis-cluster-$i" -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw CLUSTER MEET ${IPS[$j]} 6379" 2>&1 | tr -d '\r')
    echo "meet $i -> ${IPS[$j]}: $out"
  done
done

echo "===== 3. wait cluster_state:ok ====="
for t in $(seq 1 30); do
  states=""
  ok=0
  for i in 0 1 2 3 4 5; do
    s=$(kubectl --context "$CTX" -n "$NS" exec "redis-cluster-$i" -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw CLUSTER INFO' 2>/dev/null | tr -d '\r' | grep '^cluster_state:' | cut -d: -f2)
    states="$states $s"
    [ "$s" = "ok" ] && ok=$((ok+1))
  done
  echo "[$t] states:$states"
  [ "$ok" = "6" ] && break
  sleep 2
done

echo "===== 4. final topology ====="
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw CLUSTER NODES' 2>/dev/null | tr -d '\r' | awk '{print $2, $3, $9}' | sort

