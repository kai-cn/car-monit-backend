#!/usr/bin/env bash
# @description 将 Redis Cluster 6 个 PVC 无损迁移到 Longhorn 并重建集群：缩 API/Backend -> sts 0 -> 178 逐 PVC 迁移 -> sts 模板改 longhorn -> 扩到 6 -> 136 修复 cluster meet -> 恢复 API/Backend
# @author Tencent Hunyuan Hy
# @date 2027-01-02 17:20:00
# @usage bash 182-migrate-redis-longhorn.sh
# @dependencies kubectl、177/178/136 脚本；Longhorn 已就绪
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CTX="${CTX:-kind-cilium-lab}"
export KUBECONFIG="${KUBECONFIG:-${HOME}/.kube/config}"
if ! kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
  for conf in /root/.kube/kind-cilium-lab.conf /home/dev/.kube/config; do
    if [ -f "$conf" ] && KUBECONFIG="$conf" kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
      export KUBECONFIG="$conf"
      break
    fi
  done
fi
KUBECTL=(kubectl --context "$CTX")
NS=car-monit

echo ">>> [1/7] 幂等运行 177 确保 WSL iSCSI 变通层"
bash "$SCRIPT_DIR/177-setup-wsl-iscsi-hybrid.sh" >/tmp/177-182.log 2>&1 || { cat /tmp/177-182.log >&2; exit 1; }

echo ">>> [2/7] 临时缩容依赖 Redis 的 API/Backend 与 redis-cluster sts"
"${KUBECTL[@]}" -n "$NS" scale deployment car-monit-api car-monit-backend --replicas=0
"${KUBECTL[@]}" -n "$NS" scale statefulset redis-cluster --replicas=0
for i in $(seq 1 60); do
  n=$("${KUBECTL[@]}" -n "$NS" get pods -l app=redis-cluster --no-headers 2>/dev/null | wc -l)
  echo "poll $i redis pods=$n"
  [ "$n" -eq 0 ] && break
  sleep 3
done

echo ">>> [3/7] 逐个迁移 data-redis-cluster-0..5 到 Longhorn"
for i in 0 1 2 3 4 5; do
  bash "$SCRIPT_DIR/178-migrate-pvc-to-longhorn.sh" "$NS" "data-redis-cluster-$i"
done

echo ">>> [4/7] 更新 redis-cluster sts volumeClaimTemplates storageClassName=longhorn"
"${KUBECTL[@]}" -n "$NS" get sts redis-cluster -o json \
  | jq 'del(.status, .metadata.uid, .metadata.resourceVersion, .metadata.creationTimestamp, .metadata.generation, .metadata.managedFields) | .spec.volumeClaimTemplates |= map(.spec.storageClassName="longhorn")' \
  > /tmp/redis-cluster-sts.json
"${KUBECTL[@]}" -n "$NS" delete sts redis-cluster --ignore-not-found >/dev/null
"${KUBECTL[@]}" apply -f /tmp/redis-cluster-sts.json

echo ">>> [5/7] 扩回 6 副本并等待 Ready"
"${KUBECTL[@]}" -n "$NS" scale sts redis-cluster --replicas=6
for i in $(seq 1 80); do
  ok=$("${KUBECTL[@]}" -n "$NS" get pods -l app=redis-cluster --no-headers 2>/dev/null | awk '$2=="1/1" && $3=="Running" {c++} END{print c+0}')
  echo "poll $i redis ready=$ok"
  [ "$ok" -eq 6 ] && break
  sleep 5
done
"${KUBECTL[@]}" -n "$NS" get pods -l app=redis-cluster -o wide

echo ">>> [6/7] 修复 Redis Cluster（CLUSTER MEET 刷新 Pod IP）"
bash "$SCRIPT_DIR/136-repair-cluster-meet.sh" >/tmp/136-182.log 2>&1 || { cat /tmp/136-182.log >&2; exit 1; }
tail -5 /tmp/136-182.log
for i in 0 1 2 3 4 5; do
  st=$("${KUBECTL[@]}" -n "$NS" exec "redis-cluster-$i" -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw CLUSTER INFO' 2>/dev/null | tr -d '\r' | grep '^cluster_state:' || echo unknown)
  echo "redis-cluster-$i $st"
done

echo ">>> [7/7] 恢复 API/Backend = 1"
"${KUBECTL[@]}" -n "$NS" scale deployment car-monit-api car-monit-backend --replicas=1
"${KUBECTL[@]}" -n "$NS" rollout status deployment/car-monit-api --timeout=180s
"${KUBECTL[@]}" -n "$NS" rollout status deployment/car-monit-backend --timeout=180s
echo ">>> Redis Cluster Longhorn 迁移完成"
