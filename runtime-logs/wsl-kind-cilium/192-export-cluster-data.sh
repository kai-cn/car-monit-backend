#!/usr/bin/env bash
# @description 重建前数据导出：PG(pg_dump -Fc + 全局对象)、Redis Cluster(逐节点 RDB + nodes.conf)、Kafka topic 清单、关键 live YAML 快照到 /srv/car-monit/migrate/latest（重建 3master 集群前的强制步骤）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 22:45:00
# @usage bash 192-export-cluster-data.sh
# @dependencies kubectl（CTX 环境变量，默认 kind-cilium-lab）、docker；CNPG/Redis/Kafka 当前集群在运行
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
STAMP=$(date +%Y%m%d-%H%M%S)
MIG=/srv/car-monit/migrate/latest
mkdir -p "$MIG"

echo ">>> [1/6] PG：pg_dump -Fc（traffic）+ 全局对象（roles/db）"
PG_POD=$("${KUBECTL[@]}" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha -o jsonpath='{.items[0].metadata.name}')
"${KUBECTL[@]}" -n "$NS" exec "$PG_POD" -c postgres -- pg_dump -U postgres -d traffic -Fc \
  > "$MIG/traffic-$STAMP.dump"
"${KUBECTL[@]}" -n "$NS" exec "$PG_POD" -c postgres -- pg_dumpall -U postgres --globals-only \
  > "$MIG/globals-$STAMP.sql"
ls -lh "$MIG"/traffic-$STAMP.dump "$MIG"/globals-$STAMP.sql

echo ">>> [2/6] Redis Cluster：BGSAVE 后逐节点导出 RDB 与 nodes.conf（集群拓扑）"
for i in 0 1 2 3 4 5; do
  "${KUBECTL[@]}" -n "$NS" exec "redis-cluster-$i" -- sh -c \
    'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --no-auth-warning bgsave >/dev/null 2>&1 || true' >/dev/null
  sleep 3
  "${KUBECTL[@]}" -n "$NS" exec "redis-cluster-$i" -- cat /data/dump.rdb \
    > "$MIG/redis-cluster-$i-dump.rdb" 2>/dev/null || echo "WARN: node $i dump 导出失败" >&2
done
"${KUBECTL[@]}" -n "$NS" exec redis-cluster-0 -- cat /data/nodes.conf \
  > "$MIG/redis-nodes.conf" 2>/dev/null || true
ls -lh "$MIG"/redis-cluster-*-dump.rdb 2>/dev/null || true

echo ">>> [3/6] Kafka：topic/分区/ISR 与 consumer group 清单"
BIN=/opt/kafka/bin
"${KUBECTL[@]}" -n "$NS" exec kafka-ha-0 -c kafka -- "$BIN/kafka-topics.sh" --bootstrap-server localhost:9092 --describe \
  > "$MIG/kafka-topics-$STAMP.txt" 2>&1 || true
"${KUBECTL[@]}" -n "$NS" exec kafka-ha-0 -c kafka -- "$BIN/kafka-consumer-groups.sh" --bootstrap-server localhost:9092 --list \
  > "$MIG/kafka-groups-$STAMP.txt" 2>&1 || true

echo ">>> [4/6] ES：索引清单（若 ES 运行中）"
ES_POD=$("${KUBECTL[@]}" -n "$NS" get pods -l app=car-monit-es-ha --field-selector=status.phase=Running -o jsonpath='{.items[0].metadata.name}' 2>/dev/null || true)
if [ -n "$ES_POD" ]; then
  "${KUBECTL[@]}" -n "$NS" exec "$ES_POD" -c es -- curl -s 'http://127.0.0.1:9200/_cat/indices?v' \
    > "$MIG/es-indices-$STAMP.txt" 2>&1 || true
else
  echo "ES 未运行，跳过（ES 数据为可再生成索引）" | tee "$MIG/es-indices-$STAMP.txt"
fi

echo ">>> [5/6] live YAML 快照（Secrets 一并写入 /srv，不进 git）"
"${KUBECTL[@]}" -n "$NS" get cluster,deploy,sts,svc,cm,pdb,resourcequota -o yaml \
  > "$MIG/live-car-monit-$STAMP.yaml" 2>/dev/null || true
"${KUBECTL[@]}" -n lakehouse get deploy,sts,svc,cm,pdb -o yaml \
  > "$MIG/live-lakehouse-$STAMP.yaml" 2>/dev/null || true

echo ">>> [6/6] 清单与证据"
find "$MIG" -type f -printf '%s\t%p\n' | sort -k2
{
  echo "# captured at: $(date '+%Y-%m-%d %H:%M:%S')"
  echo "# command: bash 192-export-cluster-data.sh"
  ls -lh "$MIG"
} > "$SCRIPT_DIR/evidence/migrate-export.txt"
echo ">>> 导出完成：$MIG（pg_dump/globals 为关键恢复件；Redis 为 best-effort；ES/Kafka 记录清单）"
