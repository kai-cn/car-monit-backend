#!/usr/bin/env bash
# @description 应用带 timeout 保护的 redis 启动脚本配置并重启卡住的 redis-ha-0，验证新 Pod 能快速以副本重新加入
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/116-apply-timeout-fix.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s

kubectl --context "$CTX" apply -f "$BASE/21a-redis-ha.yaml" 2>&1 | tail -2
kubectl --context "$CTX" apply -f "$BASE/21b-redis-sentinel.yaml" 2>&1 | tail -2
echo "--- current topology ---"
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
echo "--- delete stuck pod redis-ha-0 (recreate with new script) ---"
kubectl --context "$CTX" -n "$NS" delete pod redis-ha-0 --force --grace-period=0 2>&1
t0=$(date +%s)
for i in $(seq 1 60); do
  phase=$(kubectl --context "$CTX" -n "$NS" get pod redis-ha-0 -o jsonpath='{.status.phase}' 2>/dev/null)
  role=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r')
  link=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli INFO replication 2>/dev/null | grep '^master_link_status:' | cut -d: -f2 | tr -d '\r')
  echo "[$i] phase=$phase role=$role link=$link"
  if [ "$phase" = "Running" ] && [ "$role" = "slave" ] && [ "$link" = "up" ]; then break; fi
  sleep 2
done
echo "rejoin_seconds=$(( $(date +%s) - t0 ))"
echo "--- redis-ha-0 startup log ---"
kubectl --context "$CTX" -n "$NS" logs redis-ha-0 -c redis --tail=15 2>&1 | tr -d '\r' | head -15
echo "--- final ---"
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
for p in redis-ha-0 redis-ha-1; do
  echo "$p role=$(kubectl --context "$CTX" -n "$NS" exec "$p" -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r') ip=$(kubectl --context "$CTX" -n "$NS" get pod "$p" -o jsonpath='{.status.podIP}')"
done
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL get-master-addr-by-name car-monit-master 2>&1 | tr -d '\r' | paste -sd' '
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL ckquorum car-monit-master 2>&1 | tr -d '\r'
