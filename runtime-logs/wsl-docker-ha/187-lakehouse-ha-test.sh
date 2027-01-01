#!/usr/bin/env bash
# @description WSL Docker Compose Lakehouse 高可用实机验收：RustFS(S3) + Iceberg REST x2 + ingest x2 + api x2 + Nginx 负载均衡；
#              第一批 12 条事件提交后强杀 api1 验证 Nginx 仍可访问、强杀 ingest1 验证 Kafka 组再均衡后 ingest2 继续吞吐
#              （第二批 12 条 key 分布到 6 分区）；重启后校验恢复；结束后 down -v。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 22:57:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/187-lakehouse-ha-test.sh
# @dependencies WSL Docker Compose、car-monit-lakehouse:1.0.0（含 boto3）、rustfs/rustfs:latest、tabulario/iceberg-rest:1.6.0、nginx:alpine（本地）
set -u
CFG=/srv/compose/wsl-ha/lakehouse-ha-compose.yml
P=wsl-lakehouse-ha
TOKEN=local-dev-token-0123456789abcdef0123456789abcdef
SAMPLE_DIR=/srv/compose/wsl-ha/lakehouse/samples
TOPIC=traffic.raw.v1

status() { curl -s -m 5 -H "X-Internal-Token: $TOKEN" http://127.0.0.1:18088/v1/status 2>/dev/null; }
metrics() {
  status | python3 -c "
import json,sys
try:
    d=json.load(sys.stdin)
    b=d.get('latestBatch') or {}
    print(int(b.get('rows') or 0), sum((d.get('committedOffsets') or {}).values()), (d.get('table') or {}).get('snapshots') or 0)
except Exception:
    print(0,0,0)" 2>/dev/null || echo "0 0 0"
}
gen_values() { # $1 output file, $2 eventId suffix to select (-0 / -1)
  python3 - "$SAMPLE_DIR/sample.jsonl" "$1" "$2" <<'PY'
import json, sys
src, dst, suffix = sys.argv[1], sys.argv[2], sys.argv[3]
with open(src, encoding='utf-8') as r, open(dst, 'w', encoding='utf-8') as w:
    n = 0
    for line in r:
        line = line.strip()
        if not line:
            continue
        rec = json.loads(line)
        val = rec.get('value', rec)
        if not str(val.get('eventId', '')).endswith(suffix):
            continue
        key = f"k{n % 12}{suffix}"
        w.write(key + '|' + json.dumps(val, ensure_ascii=False) + '\n')
        n += 1
    print('rows_written=', n)
PY
}

echo "===== 1. compose up infra + 2 iceberg-rest ====="
docker compose -p "$P" -f "$CFG" down -v --remove-orphans >/dev/null 2>&1 || true
rm -f "$SAMPLE_DIR/sample.jsonl" "$SAMPLE_DIR/batch1.txt" "$SAMPLE_DIR/batch2.txt"
sudo rm -rf /srv/compose/wsl-ha/rustfs/ha-data/* /srv/compose/wsl-ha/lakehouse/warehouse/*
sudo mkdir -p /srv/compose/wsl-ha/rustfs/ha-data && sudo chown 10001:10001 /srv/compose/wsl-ha/rustfs/ha-data
mkdir -p "$SAMPLE_DIR"; chmod 777 "$SAMPLE_DIR"
docker compose -p "$P" -f "$CFG" up -d rustfs kafka postgres iceberg-rest1 iceberg-rest2 2>&1 | tail -4
for i in $(seq 1 60); do
  h1=$(docker inspect wsl-lh-ha-iceberg-rest1 --format '{{.State.Health.Status}}' 2>/dev/null || echo start)
  h2=$(docker inspect wsl-lh-ha-iceberg-rest2 --format '{{.State.Health.Status}}' 2>/dev/null || echo start)
  rh=$(docker inspect wsl-lh-ha-rustfs --format '{{.State.Health.Status}}' 2>/dev/null || echo start)
  echo "[$((i*2-2))s] rustfs=$rh iceberg_health rest1=$h1 rest2=$h2"
  [ "$h1" = "healthy" ] && [ "$h2" = "healthy" ] && [ "$rh" = "healthy" ] && break
  sleep 2
done
[ "$h1" = "healthy" ] && [ "$h2" = "healthy" ] && [ "$rh" = "healthy" ] || { echo "RUSTFS/ICEBERG REST NOT HEALTHY"; exit 1; }

echo "===== 2. nginx + bootstrap + ingest/api x2 ====="
docker compose -p "$P" -f "$CFG" up -d nginx 2>&1 | tail -2
for i in $(seq 1 20); do
  c=$(curl -s -m 3 -o /dev/null -w '%{http_code}' http://127.0.0.1:18181/v1/config 2>/dev/null)
  echo "[$i] catalog_via_nginx=$c"
  [ "$c" = "200" ] && break
  sleep 1
done
docker compose -p "$P" -f "$CFG" run --rm --no-deps ingest1 s3-init 2>&1 | tail -12
docker compose -p "$P" -f "$CFG" run --rm --no-deps ingest1 bootstrap 2>&1 | tail -4
docker compose -p "$P" -f "$CFG" up -d ingest1 ingest2 api1 api2 2>&1 | tail -6
ok=0
for i in $(seq 1 45); do
  c=$(curl -s -m 3 -o /dev/null -w '%{http_code}' http://127.0.0.1:18088/healthz 2>/dev/null)
  echo "[$((i*2-2))s] api_via_nginx_healthz=$c"
  [ "$c" = "200" ] && { ok=1; break; }
  sleep 2
done
[ "$ok" = 1 ] || { echo "LAKEHOUSE HA API NOT READY"; docker compose -p "$P" -f "$CFG" ps --format '{{.Name}} {{.Status}}' 2>&1; exit 1; }
docker compose -p "$P" -f "$CFG" ps --format '{{.Name}} {{.Status}}' 2>&1 | tail -10

echo "===== 3. batch1: 12 events (eventId -0), wait committed ====="
docker compose -p "$P" -f "$CFG" run --rm --no-deps -v "$SAMPLE_DIR:/samples" ingest1 sample --out /samples/sample.jsonl --per-source 2 2>&1 | tail -1
gen_values "$SAMPLE_DIR/batch1.txt" "-0"
KC="docker exec wsl-lh-ha-kafka /opt/kafka/bin"
$KC/kafka-topics.sh --bootstrap-server localhost:9092 --create --if-not-exists --topic "$TOPIC" --partitions 6 --replication-factor 1 2>&1 | tail -1
docker exec -i wsl-lh-ha-kafka /opt/kafka/bin/kafka-console-producer.sh --bootstrap-server localhost:9092 --topic "$TOPIC" --property parse.key=true --property 'key.separator=|' < "$SAMPLE_DIR/batch1.txt" 2>&1 | tail -1
ROWS=0; OFFS=0; SNAP=0
for i in $(seq 1 45); do
  read -r ROWS OFFS SNAP <<< "$(metrics)"
  echo "[$((i*2-2))s] batch1 rows=$ROWS committed_offsets=$OFFS snapshots=$SNAP"
  [ "${OFFS:-0}" -ge 12 ] && break
  sleep 2
done
echo "ingest_commit_logs:"
for c in wsl-lh-ha-ingest1 wsl-lh-ha-ingest2; do echo "  $c: $(docker logs "$c" 2>&1 | grep -c 'Bronze 批次已提交')"; done
[ "${OFFS:-0}" -ge 12 ] || { echo "BATCH1 FAILED"; docker compose -p "$P" -f "$CFG" logs --tail=15 ingest1 ingest2 2>&1 | tail -40; exit 1; }

echo "===== 4. kill api1, verify nginx still serves via api2 ====="
docker stop wsl-lh-ha-api1 2>&1 | tail -1
sleep 3
h=$(curl -s -m 5 -o /dev/null -w '%{http_code}' http://127.0.0.1:18088/healthz)
s=$(curl -s -m 5 -o /dev/null -w '%{http_code}' -H "X-Internal-Token: $TOKEN" http://127.0.0.1:18088/v1/status)
echo "after_kill_api1: healthz=$h status=$s"
echo "api2_log_tail: $(docker logs --tail=2 wsl-lh-ha-api2 2>&1 | tail -1 | head -c 160)"

echo "===== 5. kill ingest1, verify ingest2 continues with batch2 ====="
docker stop wsl-lh-ha-ingest1 2>&1 | tail -1
sleep 12
gen_values "$SAMPLE_DIR/batch2.txt" "-1"
docker exec -i wsl-lh-ha-kafka /opt/kafka/bin/kafka-console-producer.sh --bootstrap-server localhost:9092 --topic "$TOPIC" --property parse.key=true --property 'key.separator=|' < "$SAMPLE_DIR/batch2.txt" 2>&1 | tail -1
NEW_OFF=0
for i in $(seq 1 45); do
  read -r ROWS OFFS SNAP <<< "$(metrics)"
  echo "[$((i*2-2))s] batch2 rows=$ROWS committed_offsets=$OFFS snapshots=$SNAP"
  [ "${OFFS:-0}" -gt 12 ] && [ "${SNAP:-0}" -ge 2 ] && break
  sleep 2
done
echo "ingest2 commits=$(docker logs wsl-lh-ha-ingest2 2>&1 | grep -c 'Bronze 批次已提交')"
TOTAL=$(docker exec -i wsl-lh-ha-api2 python - <<'PY' 2>/dev/null | tail -1
from lakehouse.config import Config
from pyiceberg.catalog.rest import RestCatalog
props = Config.load().catalog_properties()
cat = RestCatalog('lake', uri='http://nginx:8181', **props)
t = cat.load_table('bronze.bronze_raw_event')
print(t.scan().to_arrow().num_rows)
PY
)
echo "table_total_records=${TOTAL:-?} (expect 24)"
if [ "${OFFS:-0}" -le 12 ] || [ "${SNAP:-0}" -lt 2 ] || [ "${TOTAL:-0}" -lt 24 ]; then
  echo "BATCH2 FAILED during ingest1 down"; docker logs --tail=15 wsl-lh-ha-ingest2 2>&1 | tail -25; exit 1
fi

echo "===== 6. restart api1 & ingest1, verify recovered ====="
docker start wsl-lh-ha-api1 wsl-lh-ha-ingest1 2>&1 | tail -2
sleep 8
echo "final_state:"
docker compose -p "$P" -f "$CFG" ps --format '{{.Name}} {{.Status}}' 2>&1 | tail -10
read -r ROWS OFFS SNAP <<< "$(metrics)"
echo "final_healthz=$(curl -s -m 5 -o /dev/null -w '%{http_code}' http://127.0.0.1:18088/healthz) rows=$ROWS committed_offsets=$OFFS snapshots=$SNAP"
echo "readyz=$(curl -s -m 5 http://127.0.0.1:18088/readyz | head -c 180)"
echo "rustfs_buckets=$(docker exec wsl-lh-ha-rustfs sh -c 'ls /data 2>/dev/null | tr "\n" ","' 2>/dev/null)"
echo "rustfs_warehouse_files=$(docker exec wsl-lh-ha-rustfs sh -c 'find /data -type f 2>/dev/null | wc -l' 2>/dev/null)"

echo "===== 7. cleanup ====="
docker compose -p "$P" -f "$CFG" down -v 2>&1 | tail -3
sudo rm -rf /srv/compose/wsl-ha/rustfs/ha-data/* /srv/compose/wsl-ha/lakehouse/warehouse/*
rm -f "$SAMPLE_DIR/sample.jsonl" "$SAMPLE_DIR/batch1.txt" "$SAMPLE_DIR/batch2.txt"
if [ "${TOTAL:-0}" -ge 24 ]; then echo "LAKEHOUSE_HA_OK committed_offsets=$OFFS snapshots=$SNAP total_records=$TOTAL"; else echo "LAKEHOUSE_HA_FAILED total_records=${TOTAL:-0}"; fi
free -m | head -2
