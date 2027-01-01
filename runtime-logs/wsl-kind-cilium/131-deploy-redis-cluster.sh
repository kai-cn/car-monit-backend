#!/usr/bin/env bash
# @description 部署 Redis Cluster 6 节点（3主3从，带密码认证/AOF+RDB/独立PVC），执行 cluster create 建环并从当前 Sentinel 主库迁移数据
# @author Tencent Hunyuan Hy
# @date 2027-01-02 02:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/131-deploy-redis-cluster.sh
# @dependencies 清单 21c-redis-cluster.yaml；当前 Redis 数据位于 Sentinel 主库（redis-ha-0/1）；/srv/env/wsl-prod.env 可追加 REDIS_PASSWORD（不落仓库）
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
ENV_FILE=/srv/env/wsl-prod.env

echo "===== 1. ensure REDIS_PASSWORD in env file & create secrets ====="
if ! grep -q '^REDIS_PASSWORD=' "$ENV_FILE" 2>/dev/null; then
  echo "REDIS_PASSWORD=$(openssl rand -hex 16)" >> "$ENV_FILE"
  chmod 600 "$ENV_FILE" 2>/dev/null || true
fi
PW=$(grep '^REDIS_PASSWORD=' "$ENV_FILE" | head -1 | cut -d= -f2-)
echo "redis_password_len=${#PW}"
kubectl --context "$CTX" -n "$NS" create secret generic redis-auth \
  --from-literal=password="$PW" --dry-run=client -o yaml | kubectl --context "$CTX" -n "$NS" apply -f - 2>&1
kubectl --context "$CTX" -n "$NS" create secret generic redis-client-auth \
  --from-literal=SPRING_DATA_REDIS_PASSWORD="$PW" --from-literal=TRAIL_REDIS_PASSWORD="$PW" --dry-run=client -o yaml | kubectl --context "$CTX" -n "$NS" apply -f - 2>&1

echo "===== 2. apply redis-cluster manifest & wait 6 pods ====="
kubectl --context "$CTX" apply -f "$BASE/k8s/21c-redis-cluster.yaml" 2>&1 | tail -5
kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod -l app=redis-cluster --timeout=240s 2>&1
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-cluster'

echo "===== 3. cluster create (if not formed) ====="
STATE=$(kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER INFO | grep ^cluster_state' 2>/dev/null | tr -d '\r')
echo "cluster_state_before=[$STATE]"
NODES=$(kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER NODES | wc -l' 2>/dev/null | tr -d '\r')
echo "known_nodes=$NODES"
if [ "$STATE" != "cluster_state:ok" ]; then
  HOSTS=""
  for i in 0 1 2 3 4 5; do
    HOSTS="$HOSTS redis-cluster-$i.redis-cluster-headless.car-monit.svc.cluster.local:6379"
  done
  echo "creating cluster with:$HOSTS"
  kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --cluster create $HOSTS --cluster-replicas 1 --cluster-yes" 2>&1 | tail -12
fi
echo "waiting cluster_state ok..."
for i in $(seq 1 30); do
  STATE=$(kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER INFO | grep ^cluster_state' 2>/dev/null | tr -d '\r')
  echo "[$i] $STATE"
  [ "$STATE" = "cluster_state:ok" ] && break
  sleep 2
done

echo "===== 4. cluster topology summary ====="
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER NODES' 2>&1 | tr -d '\r' | awk '{print $2, $3, $8, $9}' | sort

echo "===== 5. migrate keys from current Sentinel master to cluster ====="
SENT_MIP=$(kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 --raw SENTINEL get-master-addr-by-name car-monit-master 2>/dev/null | head -1 | tr -d '\r')
echo "sentinel_master_ip=$SENT_MIP"
SRC_KEYS=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- sh -c 'redis-cli DBSIZE' 2>/dev/null | tr -d '\r')
echo "source_dbsize_hint=$SRC_KEYS"
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --cluster import redis-cluster-0.redis-cluster-headless.car-monit.svc.cluster.local:6379 --cluster-from $SENT_MIP:6379 --cluster-copy --cluster-replace" 2>&1 | tail -6

echo "===== 6. key counts across cluster masters ====="
TOTAL=0
for p in $(kubectl --context "$CTX" -n "$NS" get pods -o wide --no-headers | awk '$1 ~ /^redis-cluster-/ {print $1}'); do
  role=$(kubectl --context "$CTX" -n "$NS" exec "$p" -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw ROLE | head -1' 2>/dev/null | tr -d '\r')
  if [ "$role" = "master" ]; then
    db=$(kubectl --context "$CTX" -n "$NS" exec "$p" -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw DBSIZE' 2>/dev/null | tr -d '\r')
    echo "$p master keys=$db"
    TOTAL=$((TOTAL + ${db:-0}))
  fi
done
echo "cluster_total_keys=$TOTAL"
