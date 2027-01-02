#!/usr/bin/env bash
# @description 清理 legacy/回退残留：删除未被任何 Pod 引用的 legacy PVC、迁移后 Released 的旧 local-path PV（含节点数据目录）、孤儿 Longhorn 卷，释放磁盘与配额
# @author Tencent Hunyuan Hy
# @date 2027-01-02 21:45:00
# @usage bash 188-cleanup-legacy-pv.sh
# @dependencies kubectl、jq、docker；186 验收通过后执行（旧 PV 仅作回退备份，确认组件已在 Longhorn 上健康后清理）
set -euo pipefail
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
NODES=(cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2)

echo ">>> [1/5] 磁盘现状"
df -h / /srv | tail -2 || true

echo ">>> [2/5] 删除未被引用的 legacy PVC"
LEGACY_PVCS=(car-monit-es-data car-monit-kafka-data car-monit-pg18-data car-monit-redis-data data-redis-ha-0 data-redis-ha-1)
for pvc in "${LEGACY_PVCS[@]}"; do
  USED=$("${KUBECTL[@]}" get pods -A -o json | jq -r --arg ns "$NS" --arg pvc "$pvc" '.items[] | select(.metadata.namespace==$ns) | .metadata.name as $p | (.spec.volumes // [])[] | select(.persistentVolumeClaim.claimName==$pvc) | $p' | head -1)
  if [ -n "$USED" ]; then
    echo "SKIP: $pvc 仍被 $USED 引用"
    continue
  fi
  echo "delete pvc $pvc"
  "${KUBECTL[@]}" -n "$NS" delete pvc "$pvc" --ignore-not-found --wait=true || true
done

echo ">>> [3/5] 删除迁移产生的 Released 旧 local-path PV 及节点数据目录"
RELEASED_PVS=$("${KUBECTL[@]}" get pv -o json | jq -r '.items[] | select(.status.phase=="Released") | [.metadata.name, (.spec.claimRef.name // ""), (.spec.hostPath.path // "")] | @tsv')
echo "$RELEASED_PVS" | while IFS=$'\t' read -r pv claim path; do
  [ -z "$pv" ] && continue
  echo "delete pv $pv (claim=$claim)"
  if [ -n "$path" ]; then
    for n in "${NODES[@]}"; do
      docker exec "$n" sh -c "if [ -d '$path' ]; then rm -rf '$path' && echo cleaned $n:$path; fi" || true
    done
  fi
  "${KUBECTL[@]}" delete pv "$pv" --ignore-not-found || true
done

echo ">>> [4/5] 删除孤儿 Longhorn 卷（旧 CNPG 迁移失败产生的 pvc-28443969-*）"
for vol in $("${KUBECTL[@]}" -n longhorn-system get volumes.longhorn.io -o name | sed 's#.*namespacedName.pvc-#pvc-#;s#^volumes.longhorn.io/pvc-#pvc-#' 2>/dev/null); do
  true
done
ORPHAN=$("${KUBECTL[@]}" -n longhorn-system get volumes.longhorn.io -o json | jq -r '.items[] | select(.status.state=="detached" and (.metadata.name|test("^pvc-28443969"))) | .metadata.name')
for vol in $ORPHAN; do
  echo "delete longhorn volume $vol"
  "${KUBECTL[@]}" -n longhorn-system delete volumes.longhorn.io "$vol" --ignore-not-found || true
done

echo ">>> [5/5] 清理后现状"
"${KUBECTL[@]}" -n "$NS" get pvc -o custom-columns='NAME:.metadata.name,SC:.spec.storageClassName,SIZE:.spec.resources.requests.storage' | sort
"${KUBECTL[@]}" get pv --no-headers | awk '{print $1, $5, $6}' | head -30 || true
df -h / /srv | tail -2 || true
echo ">>> 清理完成"
