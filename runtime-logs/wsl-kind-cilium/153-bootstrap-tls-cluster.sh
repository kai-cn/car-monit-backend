#!/usr/bin/env bash
# @description 以 TLS+主机名端点模式重建 Redis Cluster 6 节点：apply 清单→等待→cluster create→校验 cluster_state/端点类型/主机名拓扑
# @author Tencent Hunyuan Hy
# @date 2027-01-02 06:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/153-bootstrap-tls-cluster.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

rcli() { local p="$1"; shift; kubectl --context "$CTX" -n "$NS" exec "$p" -c redis -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt $*" 2>/dev/null | tr -d '\r'; }

echo "===== 1. scale cluster down & wipe stale nodes.conf (fresh TLS cluster) ====="
kubectl --context "$CTX" -n "$NS" scale statefulset redis-cluster --replicas=0 2>&1
sleep 2
for i in 0 1 2 3 4 5; do
  kubectl --context "$CTX" -n "$NS" delete pvc data-redis-cluster-$i --ignore-not-found --wait=false 2>&1 | tail -0
done
sleep 4
kubectl --context "$CTX" -n "$NS" delete pod -l app=redis-cluster --force --grace-period=0 --ignore-not-found >/dev/null 2>&1 || true

echo "===== 2. apply TLS cluster manifest & start 6 pods ====="
kubectl --context "$CTX" apply -f "$BASE/k8s/21c-redis-cluster.yaml" 2>&1 | tail -4
kubectl --context "$CTX" -n "$NS" scale statefulset redis-cluster --replicas=6 2>&1
kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod -l app=redis-cluster --timeout=240s 2>&1 | tail -2

echo "===== 3. cluster create (TLS) ====="
HOSTS=""
for i in 0 1 2 3 4 5; do HOSTS="$HOSTS redis-cluster-$i.redis-cluster-headless.car-monit.svc.cluster.local:6379"; done
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -c redis -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --cluster create $HOSTS --cluster-replicas 1 --cluster-yes" 2>&1 | tail -10

for t in $(seq 1 30); do
  st=$(rcli redis-cluster-0 --raw CLUSTER INFO | grep '^cluster_state:' | cut -d: -f2)
  echo "[$t] cluster_state=$st"
  [ "$st" = "ok" ] && break
  sleep 2
done

echo "===== 4. topology & endpoint type ====="
rcli redis-cluster-0 --raw CLUSTER INFO | grep -E 'cluster_state|cluster_slots_ok|cluster_known_nodes|cluster_size'
echo "--- CLUSTER NODES (ip hostname flags slots) ---"
rcli redis-cluster-0 --raw CLUSTER NODES | awk '{print $2, $3, $4, $9}'
echo "--- CLUSTER SLOTS sample (preferred endpoint hostname expected) ---"
rcli redis-cluster-0 --raw CLUSTER SLOTS | head -12

echo "===== 5. TLS enforcement check: plaintext port closed ====="
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -c redis -- sh -c 'timeout 3 redis-cli -p 6379 --no-auth-warning -a "$REDIS_PASSWORD" PING 2>&1 | head -2' 2>&1
echo "--- TLS ping without auth (expect NOAUTH) ---"
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -c redis -- sh -c 'redis-cli --tls --cacert /tls/ca.crt -p 6379 PING 2>&1 | head -2' 2>&1
