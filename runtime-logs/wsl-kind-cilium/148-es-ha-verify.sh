#!/usr/bin/env bash
# @description ES 高可用验收：3 节点 green、索引副本分布、写入读取、强杀一个节点后读写与选举、节点回归、单节点模式切换与回切
# @author Tencent Hunyuan Hy
# @date 2027-01-02 05:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/148-es-ha-verify.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

es() { # $1 pod, rest curl args
  local pod="$1"; shift
  kubectl --context "$CTX" -n "$NS" exec "$pod" -c es -- curl -s -m 8 "$@" 2>/dev/null | tr -d '\r'
}
echo "===== 0. cluster & nodes ====="
es es-ha-0 'http://127.0.0.1:9200/_cluster/health?pretty'
echo "--- nodes ---"
es es-ha-0 'http://127.0.0.1:9200/_cat/nodes?v&h=name,node.role,heap.max,master'

echo "===== 1. create replicated index, write/read across nodes ====="
es es-ha-0 -XDELETE 'http://127.0.0.1:9200/cm-ha-test' >/dev/null
es es-ha-0 -XPUT 'http://127.0.0.1:9200/cm-ha-test' -H 'Content-Type: application/json' -d '{"settings":{"number_of_shards":2,"number_of_replicas":1}}' >/dev/null
es es-ha-0 -XPUT 'http://127.0.0.1:9200/cm-ha-test/_doc/1?refresh=true' -H 'Content-Type: application/json' -d '{"msg":"hello-ha","n":1}' >/dev/null
echo "health_after_index: $(es es-ha-1 'http://127.0.0.1:9200/_cluster/health/cm-ha-test?wait_for_status=green&timeout=30s' | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('status'),d.get('active_primary_shards'),d.get('active_shards'))" 2>/dev/null)"
echo "read_from_node2: $(es es-ha-2 'http://127.0.0.1:9200/cm-ha-test/_doc/1' | head -c 120)"
echo "shard placement:"
es es-ha-0 'http://127.0.0.1:9200/_cat/shards/cm-ha-test?v' | head -6

echo "===== 2. kill one ES node pod & verify HA ====="
VICTIM=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-es-ha --no-headers | awk '$3=="Running"{print $1}' | tail -1)
SURV=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-es-ha --no-headers | awk -v v="$VICTIM" '$1!=v && $3=="Running"{print $1; exit}')
echo "victim=$VICTIM survivor=$SURV"
kubectl --context "$CTX" -n "$NS" delete pod "$VICTIM" --force --grace-period=0 >/dev/null 2>&1
for i in 1 2 3 4 5; do
  h=$(es "$SURV" 'http://127.0.0.1:9200/_cluster/health' | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('status'),d.get('number_of_nodes'))" 2>/dev/null || echo pending)
  echo "[$i] health_after_kill=$h"
  sleep 2
done
echo "read during node loss: $(kubectl --context "$CTX" -n "$NS" exec "$SURV" -c es -- curl -s -m 8 'http://127.0.0.1:9200/cm-ha-test/_doc/1' 2>/dev/null | head -c 120)"
echo "write during node loss:"
kubectl --context "$CTX" -n "$NS" exec "$SURV" -c es -- curl -s -m 8 -XPUT 'http://127.0.0.1:9200/cm-ha-test/_doc/2?refresh=true' -H 'Content-Type: application/json' -d '{"msg":"written-during-node-loss","n":2}' 2>/dev/null | head -c 160; echo
kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready "pod/$VICTIM" --timeout=180s 2>&1 | tail -1
sleep 5
echo "health after rejoin: $(es "$SURV" 'http://127.0.0.1:9200/_cluster/health?wait_for_status=green&timeout=60s' | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('status'),d.get('number_of_nodes'))" 2>/dev/null)"

echo "===== 3. access via Service car-monit-es from other pod ====="
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- sh -c "wget -qO- -T 5 http://car-monit-es:9200/_cluster/health" 2>/dev/null | head -c 160; echo

echo "===== 4. single mode switch & verify ====="
bash "$(dirname "$0")/147-es-mode.sh" single 2>&1 | tail -8
SPOD=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-es --no-headers | awk '$3=="Running"{print $1; exit}')
echo "single_health: $(es "$SPOD" 'http://127.0.0.1:9200/_cluster/health' | head -c 120)"

echo "===== 5. switch back to HA (final state) ====="
bash "$(dirname "$0")/147-es-mode.sh" ha 2>&1 | tail -8

echo "===== 6. app health after ES switch ====="
kubectl --context "$CTX" -n "$NS" get pods 2>&1 | grep -E 'es-ha|car-monit-(api|backend|flink)' | grep -vE 'Completed|Error'
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-search-sync --tail=60 2>&1 | grep -aiE 'error|exception|es' | grep -avE 'GET_TELEMETRY|UnsupportedVersion' | tail -5 || true
