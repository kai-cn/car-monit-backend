#!/usr/bin/env bash
# @description 应用带 startupProbe 与调试日志的 redis-ha 清单并等待滚动后主从收敛
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/113-apply-redis-ha-probes.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s

kubectl --context "$CTX" apply -f "$BASE/21a-redis-ha.yaml" 2>&1 | tail -4
sleep 5
for i in $(seq 1 45); do
  phase0=$(kubectl --context "$CTX" -n "$NS" get pod redis-ha-0 -o jsonpath='{.status.phase}' 2>/dev/null)
  phase1=$(kubectl --context "$CTX" -n "$NS" get pod redis-ha-1 -o jsonpath='{.status.phase}' 2>/dev/null)
  mip=$(kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 --raw SENTINEL get-master-addr-by-name car-monit-master 2>/dev/null | head -1 | tr -d '\r')
  r0=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r')
  r1=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-1 -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r')
  echo "[$i] p0=$phase0 p1=$phase1 sentinel_master_ip=$mip r0=$r0 r1=$r1"
  if [ "$phase0" = "Running" ] && [ "$phase1" = "Running" ] && { [ "$r0" = "master" ] && [ "$r1" = "slave" ] || [ "$r1" = "master" ] && [ "$r0" = "slave" ]; }; then
    break
  fi
  sleep 2
done
echo "--- pods ---"
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
for p in redis-ha-0 redis-ha-1; do
  echo "--- $p logs (startup) ---"
  kubectl --context "$CTX" -n "$NS" logs "$p" -c redis --tail=12 2>&1 | tr -d '\r' | head -12
done
