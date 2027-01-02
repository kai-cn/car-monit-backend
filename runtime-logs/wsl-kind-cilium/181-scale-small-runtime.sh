#!/usr/bin/env bash
# @description 按 12GB 内存约束切换"小核心常驻"运行形态：Redis Cluster 6、CNPG 1（shared_buffers 128MB、256Mi/512Mi）、API/Backend/Front 1、Kafka 1、Flink JM/TM 各 1、Lakehouse api/iceberg-rest/ingest 各 1 + rustfs 1；ES/CDC/Search-sync 缩放 0
# @author Tencent Hunyuan Hy
# @date 2027-01-02 17:00:00
# @usage bash 181-scale-small-runtime.sh
# @dependencies kubectl；kubeconfig 含 kind-cilium-lab 上下文；CNPG/Redis/Kafka/Flink/Lakehouse 已部署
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
LNS=lakehouse

echo ">>> [1/5] 缩放验证对象：ES/CDC/Search-sync = 0"
"${KUBECTL[@]}" -n "$NS" scale statefulset es-ha --replicas=0
"${KUBECTL[@]}" -n "$NS" scale deployment car-monit-flink-cdc --replicas=0
"${KUBECTL[@]}" -n "$NS" scale deployment car-monit-flink-search-sync --replicas=0

echo ">>> [2/5] Lakehouse 各组件缩至 1（api/iceberg-rest/ingest=1，rustfs=1）"
"${KUBECTL[@]}" -n "$LNS" scale deployment lakehouse-api lakehouse-iceberg-rest lakehouse-ingest --replicas=1
"${KUBECTL[@]}" -n "$LNS" scale deployment rustfs --replicas=1

echo ">>> [3/5] Kafka/Flink 缩至 1（KRaft 单 broker；JM/TM 各 1 副本，仍受共享 RWO PVC nodeSelector 限制）"
"${KUBECTL[@]}" -n "$NS" scale statefulset kafka-ha --replicas=1
"${KUBECTL[@]}" -n "$NS" scale deployment flink-jobmanager flink-taskmanager --replicas=1

echo ">>> [4/5] CNPG 缩至 1 实例并调小 shared_buffers/资源（256Mi/512Mi）"
# NOTE: 单实例模式下必须删除 spec.postgresql.synchronous（CNPG 校验：synchronous.number 必须大于 0 且小于实例数）；
#       恢复 3 实例 HA 时需重新加回 synchronous 配置（见 70-cnpg.yaml / restore-ha）。
"${KUBECTL[@]}" -n "$NS" patch cluster car-monit-pg-ha --type=json \
  -p '[{"op":"remove","path":"/spec/postgresql/synchronous"}]'
"${KUBECTL[@]}" -n "$NS" patch cluster car-monit-pg-ha --type=merge -p '{
  "spec":{
    "instances":1,
    "postgresql":{"parameters":{"shared_buffers":"128MB"}},
    "resources":{"requests":{"memory":"256Mi"},"limits":{"memory":"512Mi"}}
  }
}'
echo "等待 CNPG 收敛到 1 实例..."
for i in $(seq 1 80); do
  ready=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.readyInstances}' 2>/dev/null || echo 0)
  phase=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.phase}' 2>/dev/null || echo unknown)
  echo "poll $i readyInstances=$ready phase=$phase"
  if [ "$ready" = "1" ] && echo "$phase" | grep -qi 'healthy'; then
    break
  fi
  sleep 5
done
"${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o wide
"${KUBECTL[@]}" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide

echo ">>> [5/5] 等待核心常驻组件就绪"
for i in $(seq 1 60); do
  bad=$("${KUBECTL[@]}" -n "$NS" get pods --no-headers 2>/dev/null | grep -vE 'Running|Completed' | wc -l)
  badl=$("${KUBECTL[@]}" -n "$LNS" get pods --no-headers 2>/dev/null | grep -vE 'Running|Completed' | wc -l)
  echo "poll $i non-running car-monit=$bad lakehouse=$badl"
  [ "$bad" -eq 0 ] && [ "$badl" -eq 0 ] && break
  sleep 5
done
"${KUBECTL[@]}" -n "$NS" get pods -o wide
"${KUBECTL[@]}" -n "$LNS" get pods -o wide
echo ">>> 内存"
free -m
