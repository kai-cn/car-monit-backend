#!/usr/bin/env bash
# @description kind 集群 Flink CDC（OutboxRelay）单机与高可用实机验收：单副本 1 处理 5 条 outbox→SENT 且 Kafka 偏移增加；
#              切 HA（2 副本 + 反亲和 + PDB）后校验 2/2 Ready、处理 5 条、强杀一个 Pod 后剩余副本继续处理 5 条并自动重建；清理测试行。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 16:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/190-kind-cdc-test.sh
# @dependencies kubectl(kind-cilium-lab)、k8s/41-flink-cdc.yaml 与 41a-flink-cdc-ha.yaml、kind PG/Kafka
set -u
CTX=kind-cilium-lab
NS=car-monit
KDIR=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s
TOPIC=search-sync-v2-trail

pg_primary() { kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha,role=primary -o jsonpath='{.items[0].metadata.name}'; }
PGPOD=$(pg_primary)
echo "pg_primary=$PGPOD"
psql_scala() { kubectl --context "$CTX" -n "$NS" exec "$PGPOD" -c postgres -- psql -U postgres -d traffic -Atc "$1" 2>&1; }
koff() {
  kubectl --context "$CTX" -n "$NS" exec kafka-ha-0 -c kafka -- \
    /opt/kafka/bin/kafka-get-offsets.sh --bootstrap-server car-monit-kafka:9092 --topic "$TOPIC" --time -1 2>/dev/null \
    | awk -F: '{s+=$3} END{print s+0}'
}
insert_rows() { # $1 count, $2 tag
  local n=$1 tag=$2
  psql_scala "with mx as (select coalesce(max(id),0) m from jl_data01.search_sync_outbox), ins as (select generate_series(1,$n) g) insert into jl_data01.search_sync_outbox(id,event_time,created_at,table_name,op,schema_version,status,retry_count,event_id,pk,payload) select mx.m+g, now(), now(), 2, 1, 1, 0, 0, gen_random_uuid(), 'e2e-$tag-'||g, json_build_object('cid','e2e-$tag-'||g,'extime',to_char(now(),'YYYY-MM-DD HH24:MI:SS'))::text from mx, ins;" >/dev/null
}
wait_sent() { # $1 tag
  local tag=$1
  for i in $(seq 1 40); do
    c=$(psql_scala "select count(*) from jl_data01.search_sync_outbox where pk like 'e2e-$tag-%' and status=1" | tr -d '\r')
    echo "[$((i-1))s] $tag sent=${c:-0}"
    [ "${c:-0}" -ge 5 ] && return 0
    sleep 1
  done
  return 1
}
cleanup_rows() { psql_scala "delete from jl_data01.search_sync_outbox where pk like 'e2e-cdc-kind-%'" >/dev/null; }
wait_ready() { # $1 expected replicas
  local want=$1
  for i in $(seq 1 60); do
    r=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-cdc --no-headers 2>/dev/null | awk '$2=="1/1" && $3=="Running"' | wc -l | tr -d ' ')
    echo "[$((i-1))s] cdc_ready_pods=$r/$want"
    [ "$r" -ge "$want" ] && return 0
    sleep 1
  done
  return 1
}

cleanup_rows
BEFORE=$(koff); echo "kafka_offsets_before=$BEFORE"

echo "===== 1. CDC single (41-flink-cdc.yaml) ====="
kubectl --context "$CTX" -n "$NS" delete pdb car-monit-flink-cdc-pdb --ignore-not-found >/dev/null
kubectl --context "$CTX" -n "$NS" apply -f "$KDIR/41-flink-cdc.yaml" 2>&1 | tail -2
kubectl --context "$CTX" -n "$NS" scale deploy car-monit-flink-cdc --replicas=1 >/dev/null
kubectl --context "$CTX" -n "$NS" rollout status deploy/car-monit-flink-cdc --timeout=90s 2>&1 | tail -1
wait_ready 1 || { echo "CDC SINGLE NOT READY"; exit 1; }
insert_rows 5 cdc-kind-single
wait_sent cdc-kind-single || { echo "CDC SINGLE FAILED"; kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-cdc --tail=20 2>&1 | tail -10; exit 1; }
MID=$(koff); echo "kafka_offsets_after_single=$MID delta=$((MID - BEFORE))"
kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-cdc --no-headers | awk '{print $1, $2, $3}'
cleanup_rows

echo "===== 2. CDC HA (41a-flink-cdc-ha.yaml: replicas 2 + anti-affinity + PDB) ====="
kubectl --context "$CTX" -n "$NS" apply -f "$KDIR/41a-flink-cdc-ha.yaml" 2>&1 | tail -3
kubectl --context "$CTX" -n "$NS" rollout status deploy/car-monit-flink-cdc --timeout=120s 2>&1 | tail -1
wait_ready 2 || { echo "CDC HA NOT READY"; exit 1; }
kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-cdc -o wide --no-headers | awk '{print $1, $2, $3, $7}'
echo "pdb: $(kubectl --context "$CTX" -n "$NS" get pdb car-monit-flink-cdc-pdb -o jsonpath='{.status.currentHealthy}/{.status.desiredHealthy}')"
insert_rows 5 cdc-kind-ha1
wait_sent cdc-kind-ha1 || { echo "CDC HA BATCH1 FAILED"; exit 1; }

echo "===== 3. kill one CDC pod (force) and verify remaining handles batch2 ====="
VICTIM=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-cdc --no-headers | awk '$3=="Running"{print $1}' | head -1)
echo "killing pod $VICTIM"
kubectl --context "$CTX" -n "$NS" delete pod "$VICTIM" --force --grace-period=0 2>&1 | tail -1
insert_rows 5 cdc-kind-ha2
wait_sent cdc-kind-ha2 || { echo "CDC HA BATCH2 FAILED"; kubectl --context "$CTX" -n "$NS" logs -l app=car-monit-flink-cdc --tail=20 2>&1 | tail -10; exit 1; }
echo "wait for replacement pod ready..."
wait_ready 2 || { echo "CDC HA RECREATE FAILED"; exit 1; }
AFTER=$(koff); echo "kafka_offsets_after_ha=$AFTER total_delta=$((AFTER - BEFORE))"

echo "===== 4. cleanup test rows & final state ====="
cleanup_rows
echo "remaining_test_rows=$(psql_scala "select count(*) from jl_data01.search_sync_outbox where pk like 'e2e-cdc-kind-%'" | tr -d '\r')"
kubectl --context "$CTX" -n "$NS" get deploy car-monit-flink-cdc -o jsonpath='replicas={.spec.replicas} ready={.status.readyReplicas}'; echo
if [ $((AFTER - BEFORE)) -ge 15 ]; then echo "CDC_KIND_OK offset_delta=$((AFTER - BEFORE))"; else echo "CDC_KIND_FAILED offset_delta=$((AFTER - BEFORE))"; fi
free -m | head -2
