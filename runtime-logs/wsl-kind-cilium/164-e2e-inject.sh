#!/usr/bin/env bash
# @description Flink HA 端到端数据面验证：向 device-raw-data 注入一条合成 GantryCapture 标准信封，
#              轮询验证（1）raw ODS 表落库（2）search_sync_outbox 出箱（3）zdata_trail_fitting 轨迹发布
#              （4）Redis Cluster TLS 中 trail:live:* 键写入。测试完成后打印清理 SQL，不自动删数。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 08:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/164-e2e-inject.sh
# @dependencies kubectl（kind-cilium-lab，namespace car-monit）、kafka-ha-0 /opt/kafka/bin、Python3、
#               car-monit-pg-ha（CNPG primary）、redis-cluster-0（TLS）
set -u
CTX=kind-cilium-lab
NS=car-monit
TOPIC=device-raw-data
BIG_ID=999900001
PLATE_CORE=赣A9T002
PLATE_RAW=赣A9T002
GCODE=G007636036000110010
GIP=36.101.125.110
MSG=/tmp/e2e-msg-$$.json

PG_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha,role=primary -o jsonpath='{.items[0].metadata.name}')
echo "pg_primary=$PG_POD"

echo "===== 0. pre-check: big_id must not exist ====="
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
  psql -U postgres -d traffic -Atc "select count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode where big_id=$BIG_ID" 2>&1

echo "===== 1. build synthetic envelope ====="
python3 - "$BIG_ID" "$PLATE_RAW" "$GCODE" "$GIP" "$MSG" <<'PY'
import json, sys, uuid, datetime
big_id, plate, gcode, gip, out = sys.argv[1:6]
now = datetime.datetime.now().strftime('%Y-%m-%d %H:%M:%S')
payload = {
    "big_id": big_id,
    "datauuid": str(uuid.uuid4()),
    "platenumber": plate,
    "snapshottime": now,
    "receivedtime": now,
    "loadtime": now,
    "gantrycode": gcode,
    "deviceip": gip,
    "laneid": 3,
    "platecolorcode": 2,
    "platetypecode": 1,
    "plateconfidence": 98,
    "direction": 1,
    "carbrand": "37",
    "carcolorcode": 17,
    "cartypecode": 31,
    "gradelevel": 1,
    "datasource": "1",
    "cameratype": "1",
    "snappicturepath": "http://example.invalid/e2e.jpg",
}
env = {
    "schemaVersion": 1,
    "eventId": "e2e-" + str(int(datetime.datetime.now().timestamp())),
    "pointUuid": str(uuid.uuid4()),
    "stateType": "GantryCapture",
    "plateRaw": plate,
    "locationCode": "gantry:" + gcode,
    "payload": payload,
}
open(out, 'w', encoding='utf-8').write(json.dumps(env, ensure_ascii=False))
print(open(out, encoding='utf-8').read())
PY

echo "===== 2. produce to $TOPIC ====="
kubectl --context "$CTX" -n "$NS" exec -i kafka-ha-0 -c kafka -- \
  /opt/kafka/bin/kafka-console-producer.sh --bootstrap-server kafka-ha-0:9092 --topic "$TOPIC" < "$MSG" 2>&1 | tail -2
rm -f "$MSG"

echo "===== 3. wait raw ODS row (up to 120s) ====="
RAW_OK=0
for i in $(seq 1 24); do
  cnt=$(kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
    psql -U postgres -d traffic -Atc "select count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode where big_id=$BIG_ID" 2>/dev/null | tr -d '\r')
  echo "[$((i*5-5))s] raw_row_count=${cnt:-?}"
  if [ "${cnt:-0}" -ge 1 ]; then RAW_OK=1; break; fi
  sleep 5
done
if [ "$RAW_OK" = 1 ]; then
  kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
    psql -U postgres -d traffic -Atc "select big_id, snapshottime, gantry_id, device_ip, laneid, plate_color, plate, datauuid from jl_data01.ods_rt_szdn_snapshot_flow_addcode where big_id=$BIG_ID" 2>&1
fi

echo "===== 4. wait zdata_trail_fitting row (up to 180s) ====="
FIT_OK=0
for i in $(seq 1 36); do
  cnt=$(kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
    psql -U postgres -d traffic -Atc "select count(*) from jl_data01.zdata_trail_fitting where plate='$PLATE_CORE'" 2>/dev/null | tr -d '\r')
  echo "[$((i*5-5))s] fitting_row_count=${cnt:-?}"
  if [ "${cnt:-0}" -ge 1 ]; then FIT_OK=1; break; fi
  sleep 5
done
if [ "$FIT_OK" = 1 ]; then
  kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
    psql -U postgres -d traffic -Atc "select cid, plate, point_count, trail_type, updated_at, length(trailpoints_bin) from jl_data01.zdata_trail_fitting where plate='$PLATE_CORE' order by updated_at desc limit 3" 2>&1
fi

echo "===== 5. search_sync_outbox rows for this plate ====="
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
  psql -U postgres -d traffic -Atc "select table_name, op, count(*) from jl_data01.search_sync_outbox where payload::text like '%$PLATE_CORE%' group by 1,2 order by 3 desc" 2>&1 | tail -6

echo "===== 6. Redis trail:live keys (cluster TLS) ====="
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c \
  "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --scan --pattern 'trail:live:*' 2>/dev/null" 2>/dev/null | tr -d '\r' | head -10
echo "--- redis dbsize ---"
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c \
  "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --raw DBSIZE" 2>/dev/null | tr -d '\r'

echo "===== 7. cleanup SQL (manual) ====="
echo "  delete from jl_data01.ods_rt_szdn_snapshot_flow_addcode where big_id=$BIG_ID;"
echo "  delete from jl_data01.zdata_trail_fitting where plate='$PLATE_CORE';"
echo "  delete from jl_data01.zdata_trail_cid_anchor where plate='$PLATE_CORE';"
echo "  delete from jl_data01.search_sync_outbox where payload::text like '%$PLATE_CORE%';"
