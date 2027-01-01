#!/usr/bin/env bash
# @description Flink HA 端到端补全：向 device-raw-data 注入一条 FEE_STATION_EXIT（含 en/extime 与出入口站），
#              与已注入的门架抓拍点同车牌聚合，验证 zdata_trail_fitting 落库、search_sync_outbox 出箱、
#              以及 Redis Cluster TLS 中 trail:live:* 键写入。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 09:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/167-e2e-exit.sh
# @dependencies kubectl（kind-cilium-lab，namespace car-monit）、kafka-ha-0 /opt/kafka/bin、Python3、CNPG primary、redis-cluster-0
set -u
CTX=kind-cilium-lab
NS=car-monit
TOPIC=device-raw-data
PLATE=赣A9T002
ENTOLL=S43361002F0020
EXTOLL=G60360902F0010
MSG=/tmp/e2e-exit-$$.json

PG_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha,role=primary -o jsonpath='{.items[0].metadata.name}')
echo "pg_primary=$PG_POD"

echo "===== 1. build exit envelope ====="
python3 - "$PLATE" "$ENTOLL" "$EXTOLL" "$MSG" <<'PY'
import json, sys, uuid, datetime
plate, entoll, extoll, out = sys.argv[1:5]
now = datetime.datetime.now()
entime = (now - datetime.timedelta(minutes=30)).strftime('%Y-%m-%d %H:%M:%S')
extime = now.strftime('%Y-%m-%d %H:%M:%S')
cid = 'e2e-exit-' + str(uuid.uuid4())[:8]
payload = {
    "cid": cid,
    "id": cid,
    "entime": entime,
    "extime": extime,
    "entollstationid": entoll,
    "extollstationid": extoll,
    "entolllaneid": "01",
    "extolllaneid": "02",
    "envehicleid": plate,
    "exvehicleid": plate,
    "envehicleclass": 1,
    "exvehicleclass": 1,
    "enaxlecount": 2,
    "axlecount": 2,
    "exweight": 1500,
    "fee": 12.5,
    "payfee": 12.5,
}
env = {
    "schemaVersion": 1,
    "eventId": cid,
    "pointUuid": cid,
    "stateType": "FeeStationExit",
    "plateRaw": plate,
    "locationCode": "station:" + extoll,
    "payload": payload,
}
open(out, 'w', encoding='utf-8').write(json.dumps(env, ensure_ascii=False))
print(open(out, encoding='utf-8').read())
PY

echo "===== 2. produce to $TOPIC ====="
kubectl --context "$CTX" -n "$NS" exec -i kafka-ha-0 -c kafka -- \
  /opt/kafka/bin/kafka-console-producer.sh --bootstrap-server kafka-ha-0:9092 --topic "$TOPIC" < "$MSG" 2>&1 | tail -2
rm -f "$MSG"

echo "===== 3. wait zdata_trail_fitting row (up to 180s) ====="
FIT_OK=0
for i in $(seq 1 36); do
  cnt=$(kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
    psql -U postgres -d traffic -Atc "select count(*) from jl_data01.zdata_trail_fitting where plate='$PLATE'" 2>/dev/null | tr -d '\r')
  echo "[$((i*5-5))s] fitting_row_count=${cnt:-?}"
  if [ "${cnt:-0}" -ge 1 ]; then FIT_OK=1; break; fi
  sleep 5
done
if [ "$FIT_OK" = 1 ]; then
  kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
    psql -U postgres -d traffic -Atc "select big_id, cid, plate, en_station_id, ex_station_id, entime, extime, point_count, length(trailpoints_bin) from jl_data01.zdata_trail_fitting where plate='$PLATE' order by updated_at desc limit 3" 2>&1
fi

echo "===== 4. raw exit ODS row ====="
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
  psql -U postgres -d traffic -Atc "select big_id, cid, plate, entry_station_id, exit_station_id, entime, extime from jl_data01.ods_lwzxsfsj_fee_station_exit_01 where plate='$PLATE' order by big_id desc limit 3" 2>&1

echo "===== 5. search_sync_outbox rows ====="
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
  psql -U postgres -d traffic -Atc "select table_name, op, count(*) from jl_data01.search_sync_outbox where payload::text like '%$PLATE%' group by 1,2 order by 3 desc" 2>&1 | tail -6

echo "===== 6. Redis trail:live keys (cluster TLS) ====="
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c \
  "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --scan --pattern 'trail:live:*' 2>/dev/null" 2>/dev/null | tr -d '\r' | head -10
echo "--- dbsize ---"
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c \
  "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --raw DBSIZE" 2>/dev/null | tr -d '\r'

echo "===== 7. cleanup SQL (manual) ====="
echo "  delete from jl_data01.ods_rt_szdn_snapshot_flow_addcode where plate='$PLATE';"
echo "  delete from jl_data01.ods_lwzxsfsj_fee_station_exit_01 where plate='$PLATE';"
echo "  delete from jl_data01.zdata_trail_fitting where plate='$PLATE';"
echo "  delete from jl_data01.zdata_trail_cid_anchor where plate='$PLATE';"
echo "  delete from jl_data01.search_sync_outbox where payload::text like '%$PLATE%';"
