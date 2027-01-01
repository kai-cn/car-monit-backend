#!/usr/bin/env bash
# @description 部署 Redis Sentinel 高可用：数据层(1主1从)同步旧单实例数据后提升为主、扩副本、起 3 Sentinel，并汇总状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 22:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/108-redis-ha-deploy.sh
# @dependencies 旧 car-monit-redis Deployment 仍在运行（用于首次全量同步）；镜像 redis:8.2；清单 21a/21b
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s

echo "===== 1. kind load redis:8.2 ====="
kind load docker-image redis:8.2 --name cilium-lab 2>&1 | tail -2

echo "===== 2. apply redis-ha (bootstrap replicas=1) ====="
kubectl --context "$CTX" apply -f "$BASE/21a-redis-ha.yaml" 2>&1
tr -d '\r' < "$BASE/21a-redis-ha.yaml" | sed 's/^  replicas: 2$/  replicas: 1/' | kubectl --context "$CTX" apply -f - 2>&1
kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod/redis-ha-0 --timeout=120s 2>&1

echo "===== 3. full sync from old single redis (car-monit-redis:6379) ====="
OLD_KEYS=$(kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli dbsize 2>/dev/null | tr -d '\r')
echo "old_dbsize=$OLD_KEYS"
kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli REPLICAOF car-monit-redis 6379 2>&1
for i in $(seq 1 60); do
  info=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli INFO replication 2>/dev/null | tr -d '\r')
  link=$(echo "$info" | grep '^master_link_status:' | cut -d: -f2)
  prog=$(echo "$info" | grep '^master_sync_in_progress:' | cut -d: -f2)
  sz=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli dbsize 2>/dev/null | tr -d '\r')
  echo "[$i] link=$link sync_in_progress=$prog dbsize=$sz"
  if [ "$link" = "up" ] && [ "$prog" = "0" ]; then break; fi
  sleep 2
done
echo "promote redis-ha-0:"
kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli REPLICAOF NO ONE 2>&1
sleep 2
echo "redis-ha-0 role: $(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r') dbsize=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli dbsize 2>/dev/null | tr -d '\r')"
echo "trail:live keys on new master: $(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- sh -c "redis-cli --scan --pattern 'trail:live:*' | wc -l" 2>/dev/null | tr -d '\r')"

echo "===== 4. scale redis-ha to 2 (redis-ha-1 joins as replica) ====="
kubectl --context "$CTX" -n "$NS" scale statefulset redis-ha --replicas=2 2>&1
kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod/redis-ha-1 --timeout=120s 2>&1
for i in $(seq 1 40); do
  info=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-1 -- redis-cli INFO replication 2>/dev/null | tr -d '\r')
  role=$(echo "$info" | grep '^role:' | cut -d: -f2)
  link=$(echo "$info" | grep '^master_link_status:' | cut -d: -f2)
  echo "[$i] redis-ha-1 role=$role link=$link"
  if [ "$role" = "slave" ] && [ "$link" = "up" ]; then break; fi
  sleep 2
done

echo "===== 5. apply sentinels (3) ====="
kubectl --context "$CTX" apply -f "$BASE/21b-redis-sentinel.yaml" 2>&1
kubectl --context "$CTX" -n "$NS" rollout status statefulset/redis-sentinel --timeout=120s 2>&1
sleep 8

echo "===== 6. sentinel / replication summary ====="
kubectl --context "$CTX" -n "$NS" get pods -l app=redis-ha,app=redis-sentinel -o wide 2>&1 || true
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
echo "--- sentinel-0 master addr ---"
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL get-master-addr-by-name car-monit-master 2>&1 | tr -d '\r'
echo "--- sentinel-0 ckquorum ---"
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL ckquorum car-monit-master 2>&1 | tr -d '\r'
echo "--- sentinel-0 replicas ---"
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL replicas car-monit-master 2>&1 | tr -d '\r' | paste - - - - - - - - - - - - - - - - - - - - - - | head -4
echo "--- sentinel-0 sentinels count ---"
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL sentinels car-monit-master 2>&1 | tr -d '\r' | grep -cE '^ip$|^name$' || true
