#!/usr/bin/env bash
# @description 在 Longhorn 上重建 CNPG 集群并从最近 pg_dump 备份恢复 traffic 数据（原集群因 PVC 迁移触发 CNPG unrecoverable 保护，数据经旧 PV/dump 双重保留）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 20:05:00
# @usage bash 184-rebuild-cnpg-longhorn.sh
# @dependencies kubectl、docker；70-cnpg.yaml（已更新为 1 实例/Longhorn/128MB）；car-monit-pg-backup PVC 中最新 traffic dump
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

echo ">>> [1/6] 删除旧 Cluster（PVC 由 ownerRef GC；旧 local-path PV/Longhorn 卷均已保留）"
"${KUBECTL[@]}" -n "$NS" delete cluster car-monit-pg-ha --ignore-not-found --wait=true
for i in $(seq 1 60); do
  n=$("${KUBECTL[@]}" -n "$NS" get pvc -o name 2>/dev/null | grep -c 'car-monit-pg-ha-1' || true)
  echo "poll $i old pvc left=$n"
  [ "$n" -eq 0 ] && break
  sleep 3
done

echo ">>> [2/6] 应用新 Cluster 清单（1 实例 / Longhorn / shared_buffers=128MB / 256Mi-512Mi）"
"${KUBECTL[@]}" apply -f "$SCRIPT_DIR/k8s/70-cnpg.yaml"

echo ">>> [3/6] 等待新集群 healthy"
for i in $(seq 1 90); do
  ready=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.readyInstances}' 2>/dev/null || echo 0)
  phase=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.phase}' 2>/dev/null || echo unknown)
  echo "poll $i ready=$ready phase=$phase"
  if [ "$ready" = "1" ] && echo "$phase" | grep -qi 'healthy'; then
    break
  fi
  sleep 5
done
"${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o wide
"${KUBECTL[@]}" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide

echo ">>> [4/6] 定位最新 traffic dump（car-monit-pg-backup PVC / worker 节点 hostPath）"
BP_PV=$("${KUBECTL[@]}" -n "$NS" get pvc car-monit-pg-backup -o jsonpath='{.spec.volumeName}')
BP_PATH=$("${KUBECTL[@]}" get pv "$BP_PV" -o jsonpath='{.spec.hostPath.path}')
BP_NODE=$("${KUBECTL[@]}" get pv "$BP_PV" -o jsonpath='{.spec.nodeAffinity.required.nodeSelectorTerms[0].matchExpressions[0].values[0]}')
DUMP_FILE=$(docker exec "$BP_NODE" sh -c "ls -1t $BP_PATH/traffic-*.dump | head -1")
echo "dump=$DUMP_FILE (node=$BP_NODE)"
[ -n "$DUMP_FILE" ] || { echo "ERROR: 未找到 traffic dump" >&2; exit 1; }

echo ">>> [5/6] pg_restore 恢复 traffic 数据（custom 格式，no-owner/no-privileges，属主映射到 app）"
PG_POD=$("${KUBECTL[@]}" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha -o jsonpath='{.items[0].metadata.name}')
docker exec "$BP_NODE" cat "$DUMP_FILE" \
  | "${KUBECTL[@]}" -n "$NS" exec -i "$PG_POD" -c postgres -- pg_restore -U postgres -d traffic --no-owner --no-privileges
echo "restore exit=0"

echo ">>> [6/6] 数据校验与角色属主修正"
"${KUBECTL[@]}" -n "$NS" exec "$PG_POD" -c postgres -- psql -U postgres -d traffic -Atc "SELECT count(*) FROM pg_tables WHERE schemaname='public';"
# dump 内对象属主为旧角色，统一改为 app，保证应用账号可用
"${KUBECTL[@]}" -n "$NS" exec "$PG_POD" -c postgres -- psql -U postgres -d traffic -Atc "SELECT 'ALTER TABLE public.' || quote_ident(tablename) || ' OWNER TO app;' FROM pg_tables WHERE schemaname='public' AND tableowner <> 'app'" > /tmp/reown.sql
if [ -s /tmp/reown.sql ]; then
  "${KUBECTL[@]}" -n "$NS" exec -i "$PG_POD" -c postgres -- psql -U postgres -d traffic < /tmp/reown.sql
fi
"${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o wide
echo ">>> CNPG Longhorn 重建完成"
