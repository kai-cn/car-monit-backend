#!/usr/bin/env bash
# @description 跨全部 6 个 Redis Cluster 节点扫描 trail:live:* 键（SCAN 仅扫本节点，必须逐节点执行），
#              并读取 active 指针与轨迹 JSON 摘要，验证 Flink Redis 实时轨迹 Sink 写入。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 09:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/168-scan-redis-allnodes.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
for i in 0 1 2 3 4 5; do
  pod="redis-cluster-$i"
  out=$(kubectl --context "$CTX" -n "$NS" exec "$pod" -- sh -c \
    "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --scan --pattern 'trail:live:*' 2>/dev/null" 2>/dev/null | tr -d '\r')
  echo "[$pod] trail_live_keys:"
  if [ -z "$out" ]; then echo "  <none>"; else echo "$out" | sed 's/^/  /'; fi
done
echo "===== read active pointer via cluster routing ====="
ACT=$(kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c \
  "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --raw GET 'trail:live:plate:{赣A9T002}:active' 2>/dev/null" 2>/dev/null | tr -d '\r')
echo "active_key_for_plate=[$ACT]"
if [ -n "$ACT" ]; then
  VAL=$(kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c \
    "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --raw GET '$ACT' 2>/dev/null" 2>/dev/null | tr -d '\r')
  echo "value_prefix=${VAL:0:400}"
fi
