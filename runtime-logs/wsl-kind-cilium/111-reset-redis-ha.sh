#!/usr/bin/env bash
# @description 重建干净的 Redis Sentinel 拓扑（移除 RESET 广播后）：清哨兵→重建数据主从→部署哨兵→确认哨兵已发现副本
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/111-reset-redis-ha.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s

echo "===== 1. delete sentinels & redis pods ====="
kubectl --context "$CTX" -n "$NS" delete statefulset redis-sentinel --ignore-not-found 2>&1
kubectl --context "$CTX" -n "$NS" wait --for=delete pod -l app=redis-sentinel --timeout=60s 2>&1 || true
kubectl --context "$CTX" -n "$NS" delete pod redis-ha-0 redis-ha-1 --force --grace-period=0 2>&1
kubectl --context "$CTX" apply -f "$BASE/21a-redis-ha.yaml" 2>&1 | tail -3
kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod/redis-ha-0 pod/redis-ha-1 --timeout=120s 2>&1

echo "===== 2. ensure redis-ha-0 master / redis-ha-1 slave, link up ====="
for i in $(seq 1 30); do
  r0=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r')
  r1=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-1 -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r')
  link=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-1 -- redis-cli INFO replication 2>/dev/null | grep '^master_link_status:' | cut -d: -f2 | tr -d '\r')
  echo "[$i] r0=$r0 r1=$r1 link=$link"
  if [ "$r0" = "master" ] && [ "$r1" = "slave" ] && [ "$link" = "up" ]; then break; fi
  sleep 2
done

echo "===== 3. apply sentinel ====="
kubectl --context "$CTX" apply -f "$BASE/21b-redis-sentinel.yaml" 2>&1 | tail -3
kubectl --context "$CTX" -n "$NS" rollout status statefulset/redis-sentinel --timeout=120s 2>&1 | tail -2
sleep 10

echo "===== 4. sentinel discovers master + replica + peers ====="
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL get-master-addr-by-name car-monit-master 2>&1 | tr -d '\r' | paste -sd' '
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL ckquorum car-monit-master 2>&1 | tr -d '\r'
echo "num-slaves=$(kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL master car-monit-master 2>/dev/null | tr -d '\r' | grep -A1 '^num-slaves$' | tail -1)"
echo "num-other-sentinels=$(kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL master car-monit-master 2>/dev/null | tr -d '\r' | grep -A1 '^num-other-sentinels$' | tail -1)"
for p in redis-ha-0 redis-ha-1; do
  echo "$p role=$(kubectl --context "$CTX" -n "$NS" exec "$p" -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r') ip=$(kubectl --context "$CTX" -n "$NS" get pod "$p" -o jsonpath='{.status.podIP}')"
done
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
