#!/usr/bin/env bash
# @description WSL Docker Compose Lakehouse 单机实机验收：Kafka + RustFS(S3) + PG Catalog + Iceberg REST + ingest/api 单副本；
#              先起基础存储并无竞态执行 s3-init/bootstrap 建桶建表，再启动 ingest/api；sample 生成 12 条样本→转换为 Kafka value 生产→
#              ingest 落 Iceberg（warehouse 在 RustFS S3）→API /v1/status 校验 committedOffsets 与 latestBatch.rows；结束后 down -v。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 22:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/186-lakehouse-single-test.sh
# @dependencies WSL Docker Compose、car-monit-lakehouse:1.0.0（含 boto3）、rustfs/rustfs:latest、tabulario/iceberg-rest:1.6.0、172 准备的 /srv/compose/wsl-ha/lakehouse 与 rustfs/data
set -u
CFG=/srv/compose/wsl-ha/lakehouse-single-compose.yml
P=wsl-lakehouse-single
TOKEN=local-dev-token-0123456789abcdef0123456789abcdef
SAMPLE_DIR=/srv/compose/wsl-ha/lakehouse/samples
TOPIC=traffic.raw.v1

echo "===== 1. compose up lakehouse infra (rustfs/kafka/postgres/iceberg-rest) ====="
docker compose -p "$P" -f "$CFG" down -v --remove-orphans >/dev/null 2>&1 || true
rm -f "$SAMPLE_DIR/sample.jsonl" "$SAMPLE_DIR/values.jsonl"
sudo rm -rf /srv/compose/wsl-ha/rustfs/data/* /srv/compose/wsl-ha/lakehouse/warehouse/*
sudo mkdir -p /srv/compose/wsl-ha/rustfs/data && sudo chown 10001:10001 /srv/compose/wsl-ha/rustfs/data
mkdir -p "$SAMPLE_DIR"; chmod 777 "$SAMPLE_DIR"
docker compose -p "$P" -f "$CFG" up -d rustfs kafka postgres iceberg-rest 2>&1 | tail -6
for i in $(seq 1 60); do
  st=$(docker inspect wsl-lh-single-iceberg-rest --format '{{.State.Health.Status}}' 2>/dev/null || echo start)
  rst=$(docker inspect wsl-lh-single-rustfs --format '{{.State.Health.Status}}' 2>/dev/null || echo start)
  echo "[$((i*2-2))s] rustfs_health=$rst iceberg_rest_health=$st"
  [ "$st" = "healthy" ] && [ "$rst" = "healthy" ] && break
  sleep 2
done
[ "$st" = "healthy" ] && [ "$rst" = "healthy" ] || { echo "RUSTFS/ICEBERG REST NOT HEALTHY"; exit 1; }

echo "===== 2. s3-init & bootstrap Iceberg tables (one-shot) ====="
docker compose -p "$P" -f "$CFG" run --rm --no-deps ingest s3-init 2>&1 | tail -12
docker compose -p "$P" -f "$CFG" run --rm --no-deps ingest bootstrap 2>&1 | tail -5

echo "===== 3. start ingest + api ====="
docker compose -p "$P" -f "$CFG" up -d ingest api 2>&1 | tail -4
ok=0
for i in $(seq 1 45); do
  body=$(curl -s -m 3 http://127.0.0.1:18088/healthz 2>/dev/null || true)
  st=$(printf '%s' "$body" | python3 -c "import json,sys;print(json.load(sys.stdin).get('status',''))" 2>/dev/null)
  echo "[$((i*2-2))s] api_healthz=${st:-none}"
  if [ "$st" = "ok" ]; then ok=1; break; fi
  sleep 2
done
[ "$ok" = 1 ] || { echo "LAKEHOUSE API NOT READY"; docker compose -p "$P" -f "$CFG" logs --tail=20 ingest api 2>&1 | tail -40; exit 1; }
docker compose -p "$P" -f "$CFG" ps --format '{{.Name}} {{.Status}}' 2>&1 | tail -8

echo "===== 4. generate 12 sample events & produce to Kafka ====="
docker compose -p "$P" -f "$CFG" run --rm --no-deps -v "$SAMPLE_DIR:/samples" ingest sample --out /samples/sample.jsonl --per-source 1 2>&1 | tail -2
python3 - "$SAMPLE_DIR/sample.jsonl" "$SAMPLE_DIR/values.jsonl" <<'PY'
import json, sys
src, dst = sys.argv[1], sys.argv[2]
n = 0
with open(src, encoding='utf-8') as r, open(dst, 'w', encoding='utf-8') as w:
    for line in r:
        line = line.strip()
        if not line:
            continue
        rec = json.loads(line)
        val = rec.get('value', rec)
        w.write(json.dumps(val, ensure_ascii=False) + '\n')
        n += 1
print('sample_lines=', n)
PY
KC="docker exec wsl-lh-single-kafka /opt/kafka/bin"
$KC/kafka-topics.sh --bootstrap-server localhost:9092 --create --if-not-exists --topic "$TOPIC" --partitions 6 --replication-factor 1 2>&1 | tail -1
docker exec -i wsl-lh-single-kafka /opt/kafka/bin/kafka-console-producer.sh --bootstrap-server localhost:9092 --topic "$TOPIC" < "$SAMPLE_DIR/values.jsonl" 2>&1 | tail -1
echo "topic_latest_offsets:"; $KC/kafka-get-offsets.sh --bootstrap-server localhost:9092 --topic "$TOPIC" --time -1 2>&1 | tail -7

echo "===== 5. wait ingest commit (API /v1/status) ====="
ROWS=0; OFFS=0; STATUS=""
for i in $(seq 1 45); do
  STATUS=$(curl -s -m 5 -H "X-Internal-Token: $TOKEN" http://127.0.0.1:18088/v1/status 2>/dev/null || true)
  read -r ROWS OFFS <<< "$(printf '%s' "$STATUS" | python3 -c "
import json,sys
try:
    d=json.load(sys.stdin)
    rows=(d.get('latestBatch') or {}).get('rows') or 0
    offs=sum((d.get('committedOffsets') or {}).values())
    print(rows, offs)
except Exception:
    print(0, 0)
" 2>/dev/null)"
  echo "[$((i*2-2))s] latestBatch.rows=${ROWS:-0} committed_offsets=${OFFS:-0}"
  [ "${OFFS:-0}" -ge 12 ] && break
  sleep 2
done
echo "--- status summary ---"
printf '%s' "$STATUS" | python3 -c "import json,sys;d=json.load(sys.stdin);print('latestBatch=',d.get('latestBatch'),'committedOffsets=',d.get('committedOffsets'),'tableSnapshots=',(d.get('table') or {}).get('snapshots'),'registrySources=',(d.get('registry') or {}).get('sources'))" 2>/dev/null || printf '%s' "$STATUS" | head -c 500
echo
echo "readyz_http=$(curl -s -m 5 -o /dev/null -w '%{http_code}' http://127.0.0.1:18088/readyz) body=$(curl -s -m 5 http://127.0.0.1:18088/readyz | head -c 200)"
echo "metrics_lines=$(curl -s -m 5 http://127.0.0.1:18088/metrics | wc -l | tr -d ' ')"
echo "ingest_log_tail:"; docker logs --tail=6 wsl-lh-single-ingest 2>&1 | tail -6
echo "rustfs_buckets=$(docker exec wsl-lh-single-rustfs sh -c 'ls /data 2>/dev/null | tr "\n" ","' 2>/dev/null)"
echo "rustfs_warehouse_files=$(docker exec wsl-lh-single-rustfs sh -c 'find /data -type f 2>/dev/null | wc -l' 2>/dev/null)"

echo "===== 6. cleanup ====="
docker compose -p "$P" -f "$CFG" down -v 2>&1 | tail -3
sudo rm -rf /srv/compose/wsl-ha/rustfs/data/* /srv/compose/wsl-ha/lakehouse/warehouse/*
rm -f "$SAMPLE_DIR/sample.jsonl" "$SAMPLE_DIR/values.jsonl"
if [ "${OFFS:-0}" -ge 12 ]; then echo "LAKEHOUSE_SINGLE_OK committed_offsets=$OFFS rows=$ROWS"; else echo "LAKEHOUSE_SINGLE_FAILED committed_offsets=${OFFS:-0}"; fi
free -m | head -2
