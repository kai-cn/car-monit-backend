#!/usr/bin/env bash
# @description 清理端到端注入产生的测试数据：PG 中车牌 赣A9T002 的 ODS/轨迹/出箱/anchor 行，
#              Redis Cluster 中对应 trail:live:* 键；保留 Kafka 中已消费的合成消息（仅记录偏移）。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 09:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/169-cleanup-e2e.sh
# @dependencies kubectl（kind-cilium-lab，namespace car-monit）、CNPG primary、redis-cluster-0
set -u
CTX=kind-cilium-lab
NS=car-monit
PLATE=赣A9T002
PG_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha,role=primary -o jsonpath='{.items[0].metadata.name}')
echo "pg_primary=$PG_POD"

echo "===== 1. PG cleanup ====="
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- psql -U postgres -d traffic -c "
delete from jl_data01.ods_rt_szdn_snapshot_flow_addcode where plate='$PLATE';
delete from jl_data01.ods_lwzxsfsj_fee_station_exit_01 where plate='$PLATE';
delete from jl_data01.zdata_trail_fitting where plate='$PLATE';
delete from jl_data01.zdata_trail_cid_anchor where plate='$PLATE';
delete from jl_data01.search_sync_outbox where payload::text like '%$PLATE%';
" 2>&1

echo "===== 2. PG residual counts ====="
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- psql -U postgres -d traffic -Atc "
select 'ods_gantry_plate', count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode where plate='$PLATE'
union all select 'fitting_plate', count(*) from jl_data01.zdata_trail_fitting where plate='$PLATE'
union all select 'anchor_plate', count(*) from jl_data01.zdata_trail_cid_anchor where plate='$PLATE'
union all select 'outbox_plate', count(*) from jl_data01.search_sync_outbox where payload::text like '%$PLATE%';
" 2>&1

echo "===== 3. Redis keys cleanup (cluster routing) ====="
for key in \
  "trail:live:{$PLATE}:52d3cdb2fc6f9c8199de50da2c3796b0" \
  "trail:live:{$PLATE}:08377bfcab5c114e9b810311e8b4235f" \
  "trail:live:plate:{$PLATE}:active"; do
  res=$(kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c \
    "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --raw DEL '$key' 2>/dev/null" 2>/dev/null | tr -d '\r')
  echo "DEL $key -> ${res:-?}"
done

echo "===== 4. Redis residual scan across nodes ====="
for i in 0 1 2 3 4 5; do
  out=$(kubectl --context "$CTX" -n "$NS" exec "redis-cluster-$i" -- sh -c \
    "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --scan --pattern 'trail:live:*' 2>/dev/null" 2>/dev/null | tr -d '\r')
  echo "[redis-cluster-$i] ${out:-<none>}"
done

echo "===== 5. Kafka synthetic message offsets (informational) ====="
kubectl --context "$CTX" -n "$NS" exec kafka-ha-0 -c kafka -- \
  /opt/kafka/bin/kafka-get-offsets.sh --bootstrap-server kafka-ha-0:9092 --topic device-raw-data --time -1 2>&1 | tail -5
