#!/usr/bin/env bash
# @description 以“主机名寻址 + replica-announce-ip=FQDN”模式重建干净 Redis 主从与 3 Sentinel，并确认 Sentinel 记录的是 FQDN
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/118-reset-redis-ha-hostnames.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s
S="kubectl --context $CTX -n $NS exec redis-sentinel-0 -- redis-cli -p 26379"

echo "===== 1. update configmaps & remove sentinels ====="
kubectl --context "$CTX" apply -f "$BASE/21a-redis-ha.yaml" 2>&1 | tail -3
kubectl --context "$CTX" apply -f "$BASE/21b-redis-sentinel.yaml" 2>&1 | tail -3
kubectl --context "$CTX" -n "$NS" delete statefulset redis-sentinel --ignore-not-found 2>&1
kubectl --context "$CTX" -n "$NS" wait --for=delete pod -l app=redis-sentinel --timeout=60s 2>&1 || true

echo "===== 2. recreate redis pods cold (no sentinel -> redis-ha-0 master, redis-ha-1 replica) ====="
kubectl --context "$CTX" -n "$NS" delete pod redis-ha-0 redis-ha-1 --force --grace-period=0 2>&1
for i in $(seq 1 30); do
  r0=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r')
  r1=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-1 -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r')
  link=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-1 -- redis-cli INFO replication 2>/dev/null | grep '^master_link_status:' | cut -d: -f2 | tr -d '\r')
  echo "[$i] r0=$r0 r1=$r1 link=$link"
  if [ "$r0" = "master" ] && [ "$r1" = "slave" ] && [ "$link" = "up" ]; then break; fi
  sleep 2
done
echo "startup log r0:"; kubectl --context "$CTX" -n "$NS" logs redis-ha-0 -c redis --tail=3 2>&1 | tr -d '\r'
echo "startup log r1:"; kubectl --context "$CTX" -n "$NS" logs redis-ha-1 -c redis --tail=3 2>&1 | tr -d '\r'

echo "===== 3. apply sentinel (hostname monitor) ====="
kubectl --context "$CTX" apply -f "$BASE/21b-redis-sentinel.yaml" 2>&1 | tail -3
kubectl --context "$CTX" -n "$NS" rollout status statefulset/redis-sentinel --timeout=120s 2>&1 | tail -1
sleep 12

echo "===== 4. sentinel view (expect FQDN master + FQDN replica) ====="
$S SENTINEL get-master-addr-by-name car-monit-master 2>&1 | tr -d '\r' | paste -sd' '
$S SENTINEL ckquorum car-monit-master 2>&1 | tr -d '\r'
echo "--- sentinel master key fields ---"
$S SENTINEL master car-monit-master 2>&1 | tr -d '\r' | paste - - | grep -E '^(ip|port|num-slaves|flags)' || true
echo "--- sentinel replicas ---"
$S SENTINEL replicas car-monit-master 2>&1 | tr -d '\r' | paste -sd' ' | sed 's/name/\nname/g' | cut -c1-160
echo
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
