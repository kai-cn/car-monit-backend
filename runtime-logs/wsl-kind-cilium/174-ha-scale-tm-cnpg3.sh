#!/usr/bin/env bash
# @description 附加 HA 提升：Flink TaskManager 扩到 2 副本（PDB 允许 1 个驱逐）；CNPG 从 2 实例扩到 3 实例并跨 3 节点打散（第 3 实例通过 CNPG affinity.tolerations 调度到 control-plane，验证同步复制）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 01:15:00
# @usage bash 174-ha-scale-tm-cnpg3.sh
# @dependencies kubectl、jq；kubeconfig 含 kind-cilium-lab 上下文；CNPG Cluster car-monit-pg-ha 已运行；节点为 control-plane + 2 worker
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

echo ">>> [1/4] Flink TaskManager 扩到 2 副本"
"${KUBECTL[@]}" -n "$NS" scale deployment flink-taskmanager --replicas=2
"${KUBECTL[@]}" -n "$NS" rollout status deployment/flink-taskmanager --timeout=240s
"${KUBECTL[@]}" -n "$NS" get pods -l app=car-monit-flink-ha,component=taskmanager -o wide
"${KUBECTL[@]}" -n "$NS" get pdb flink-taskmanager-pdb

echo ">>> [2/4] CNPG 扩到 3 实例并添加 control-plane toleration（仅 CNPG Pod）"
PATCH='{"spec":{"instances":3,"affinity":{"tolerations":[{"key":"node-role.kubernetes.io/control-plane","operator":"Exists","effect":"NoSchedule"}]}}}'
"${KUBECTL[@]}" -n "$NS" patch cluster car-monit-pg-ha --type=merge -p "$PATCH"

echo ">>> [3/4] 等待 3 个 CNPG 实例 Running/Ready 且 3 节点打散"
for i in $(seq 1 60); do
  READY=$( "${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.readyInstances}' 2>/dev/null || true)
  PODS=$("${KUBECTL[@]}" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers 2>/dev/null | wc -l)
  OKPODS=$("${KUBECTL[@]}" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers 2>/dev/null | awk '$3=="Running" && $2 ~ /^1\/1/ {c++} END{print c+0}')
  echo "[poll $i] readyInstances=${READY:-0} pods=$PODS runningReady=$OKPODS"
  if [ "${READY:-0}" = "3" ] && [ "$OKPODS" -eq 3 ]; then
    break
  fi
  sleep 5
done
"${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o wide
"${KUBECTL[@]}" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide
"${KUBECTL[@]}" -n "$NS" get pvc -l cnpg.io/cluster=car-monit-pg-ha -o custom-columns='NAME:.metadata.name,STATUS:.status.phase,SIZE:.spec.resources.requests.storage,SC:.spec.storageClassName' || true

NODES=$("${KUBECTL[@]}" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers -o custom-columns='NAME:.metadata.name,NODE:.spec.nodeName' | awk '{print $2}' | sort -u | wc -l)
if [ "$NODES" -eq 3 ]; then
  echo "OK: CNPG 3 实例分布在 3 个节点"
else
  echo "WARN: CNPG 实例仅分布在 $NODES 个节点（期望 3）" >&2
fi

echo ">>> [4/4] 校验同步复制与 PDB 自动化"
PRIM=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.currentPrimary}')
echo "currentPrimary=$PRIM"
"${KUBECTL[@]}" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -Atc 'SHOW synchronous_commit;'
"${KUBECTL[@]}" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -Atc 'SHOW synchronous_standby_names;'
"${KUBECTL[@]}" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -Atc 'SELECT application_name,state,sync_state FROM pg_stat_replication ORDER BY application_name;'
"${KUBECTL[@]}" -n "$NS" get pdb -l cnpg.io/cluster=car-monit-pg-ha
"${KUBECTL[@]}" -n "$NS" get pdb
echo ">>> 附加 HA 提升完成"
