#!/usr/bin/env bash
# @description 将 CNPG 主实例 PVC(car-monit-pg-ha-1) 无损迁移到 Longhorn：暂停 operator -> 删除实例 Pod -> 178 迁移 -> 恢复 operator 并等待 healthy -> 清理 pg-ha-2/3 旧 PVC
# @author Tencent Hunyuan Hy
# @date 2027-01-02 17:40:00
# @usage bash 183-migrate-cnpg-longhorn.sh
# @dependencies kubectl、177/178 脚本；CNPG cluster 已缩至 1 实例且 healthy；Longhorn 已就绪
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
CNS=cnpg-system
PVC=car-monit-pg-ha-1

echo ">>> [1/6] 幂等运行 177 确保 WSL iSCSI 变通层"
bash "$SCRIPT_DIR/177-setup-wsl-iscsi-hybrid.sh" >/tmp/177-183.log 2>&1 || { cat /tmp/177-183.log >&2; exit 1; }

INSTANCES=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.spec.instances}')
READY=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.readyInstances}')
echo ">>> [2/6] 前置校验：cluster instances=$INSTANCES ready=$READY（必须为 1/1）"
if [ "$INSTANCES" != "1" ] || [ "$READY" != "1" ]; then
  echo "ERROR: 请先执行 181-scale-small-runtime.sh 将 CNPG 缩至 1 实例且 healthy" >&2
  exit 1
fi

OP_DEPLOY=$("${KUBECTL[@]}" -n "$CNS" get deploy -o jsonpath='{.items[0].metadata.name}' 2>/dev/null || true)
if [ -z "$OP_DEPLOY" ]; then
  echo "ERROR: 未找到 CNPG operator deployment" >&2
  exit 1
fi
echo ">>> [3/6] 暂停 CNPG operator ($CNS/$OP_DEPLOY -> 0)"
"${KUBECTL[@]}" -n "$CNS" scale deployment "$OP_DEPLOY" --replicas=0
for i in $(seq 1 40); do
  n=$("${KUBECTL[@]}" -n "$CNS" get pods --no-headers 2>/dev/null | wc -l)
  echo "poll $i operator pods=$n"
  [ "$n" -eq 0 ] && break
  sleep 3
done

echo ">>> [4/6] 停止 PG 实例 Pod（operator 已暂停，Pod 不会被自动重建）"
"${KUBECTL[@]}" -n "$NS" delete pod car-monit-pg-ha-1 --force --grace-period=0 --ignore-not-found >/dev/null 2>&1 || true
for i in $(seq 1 40); do
  n=$("${KUBECTL[@]}" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers 2>/dev/null | wc -l)
  echo "poll $i pg pods=$n"
  [ "$n" -eq 0 ] && break
  sleep 3
done

echo ">>> [5/6] 迁移 PVC $PVC 到 Longhorn（178 脚本：Retain 旧 PV + hostPath tar 复制 + diff 校验）"
bash "$SCRIPT_DIR/178-migrate-pvc-to-longhorn.sh" "$NS" "$PVC"

echo ">>> [6/6] 恢复 operator 并等待 CNPG healthy"
"${KUBECTL[@]}" -n "$CNS" scale deployment "$OP_DEPLOY" --replicas=1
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
PRIM=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.currentPrimary}')
"${KUBECTL[@]}" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -Atc 'SELECT 1;'
echo ">>> 清理已下线的 pg-ha-2/3 旧 PVC（local-path）"
"${KUBECTL[@]}" -n "$NS" delete pvc car-monit-pg-ha-2 car-monit-pg-ha-3 --ignore-not-found --wait=true || true
"${KUBECTL[@]}" -n "$NS" get pvc | grep pg-ha || true
echo ">>> CNPG Longhorn 迁移完成"
