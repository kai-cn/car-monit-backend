#!/usr/bin/env bash
# @description v2.1 二.6 PDB 覆盖修正：删除匹配 0 Pod 的 car-monit-pg18-pdb 反模式，补齐 ES/Kafka/Flink JM/TM/Redis Cluster 五个关键 PDB，并保留单副本入口 PDB
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:55:00
# @usage bash 170-pdb-coverage-fix.sh（root/dev 均可，须可访问 kind 集群）
# @dependencies kubectl；kubeconfig 含 kind-cilium-lab 上下文；同目录 k8s/60-ha.yaml
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CTX="${CTX:-kind-cilium-lab}"

# NOTE: root 默认 kubeconfig 可能只指向历史 k3d 集群；按顺序寻找含 kind-cilium-lab 上下文的 kubeconfig，
# 避免误操作其他集群。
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

echo ">>> [1/4] 清理反模式 PDB：car-monit-pg18-pdb（匹配 0 Pod 且 maxUnavailable=0）"
"${KUBECTL[@]}" -n "$NS" delete pdb car-monit-pg18-pdb --ignore-not-found

echo ">>> [2/4] 应用全量 PDB 清单 k8s/60-ha.yaml"
"${KUBECTL[@]}" -n "$NS" apply -f "$SCRIPT_DIR/k8s/60-ha.yaml"

echo ">>> [3/4] 等待 PDB 状态收敛"
sleep 3
"${KUBECTL[@]}" -n "$NS" get pdb

echo ">>> [4/4] 校验门禁：5 个新增 PDB 存在、pg18-pdb 不存在、ALLOWED 非负"
EXPECTED="car-monit-api-pdb car-monit-backend-pdb car-monit-front-pdb car-monit-flink-cdc-pdb car-monit-pg-ha-primary es-ha-pdb kafka-ha-pdb flink-jobmanager-pdb flink-taskmanager-pdb redis-cluster-pdb"
FAILED=0
for pdb in $EXPECTED; do
  if ! "${KUBECTL[@]}" -n "$NS" get pdb "$pdb" >/dev/null 2>&1; then
    echo "ERROR: 缺少 PDB $pdb" >&2
    FAILED=1
  fi
done
if "${KUBECTL[@]}" -n "$NS" get pdb car-monit-pg18-pdb >/dev/null 2>&1; then
  echo "ERROR: car-monit-pg18-pdb 仍存在" >&2
  FAILED=1
fi
# ALLOWED DISRUPTIONS 为负说明实际健康副本低于 minAvailable，需要先排查 Pod 状态
NEG=$("${KUBECTL[@]}" -n "$NS" get pdb -o json | jq -r '.items[] | select((.status.disruptionsAllowed // 0) < 0) | .metadata.name')
if [ -n "$NEG" ]; then
  echo "ERROR: 以下 PDB ALLOWED DISRUPTIONS 为负: $NEG" >&2
  FAILED=1
fi
# 每个新增 PDB 的 selector 必须实际匹配到 Pod，防止照抄手册标签导致匹配 0 Pod（例如 es-ha 实际标签是 car-monit-es-ha）
for name_label in "es-ha-pdb=car-monit-es-ha" "kafka-ha-pdb=car-monit-kafka-ha" "redis-cluster-pdb=redis-cluster"; do
  pdb="${name_label%%=*}"
  app="${name_label#*=}"
  COUNT=$("${KUBECTL[@]}" -n "$NS" get pods -l "app=$app" --no-headers 2>/dev/null | wc -l)
  if [ "$COUNT" -lt 1 ]; then
    echo "ERROR: $pdb 的 selector(app=$app) 匹配 0 个 Pod，请检查标签" >&2
    FAILED=1
  else
    echo "OK: $pdb selector(app=$app) 匹配 $COUNT 个 Pod"
  fi
done
for pair in "jobmanager:car-monit-flink-ha" "taskmanager:car-monit-flink-ha"; do
  comp="${pair%%:*}"
  app="${pair#*:}"
  COUNT=$("${KUBECTL[@]}" -n "$NS" get pods -l "app=$app,component=$comp" --no-headers 2>/dev/null | wc -l)
  echo "OK: flink-$comp selector(app=$app,component=$comp) 匹配 $COUNT 个 Pod"
  if [ "$COUNT" -lt 1 ]; then
    echo "ERROR: flink-$comp PDB 匹配 0 个 Pod" >&2
    FAILED=1
  fi
done
if [ "$FAILED" -ne 0 ]; then
  echo "PDB 覆盖校验失败" >&2
  exit 1
fi
echo ">>> PDB 覆盖修正完成"
