#!/usr/bin/env bash
# @description kind 集群 Lakehouse 单机与高可用实机验收（RustFS S3 warehouse）：
#              先在 CNPG PG 建 iceberg 库/角色；apply common（含 RustFS）+single（iceberg-rest/ingest/api 各 1 副本），
#              生产 12 条样本→API committedOffsets=12 且表 12 行；再 apply HA（各 2 副本+PDB），生产第二批 12 条→24 行；
#              强杀一个 ingest Pod 期间生产第三批 12 条→36 行并恢复 2/2；强杀一个 api Pod 验证 Service 仍可用；
#              不清理 lakehouse 命名空间（保留最终 HA 部署 + RustFS 对象存储数据）。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/192-kind-lakehouse-test.sh
# @dependencies kubectl(kind-cilium-lab)、镜像 car-monit-lakehouse:kind（含 boto3）/ tabulario/iceberg-rest:1.6.0 / rustfs/rustfs:latest（已 kind load）、Kafka HA、CNPG PG HA
set -u
CTX=kind-cilium-lab
NS=lakehouse
CNS=car-monit
KDIR=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s
TOKEN=local-dev-token-0123456789abcdef0123456789abcdef
TOPIC=traffic.raw.v1
SAMPLE_DIR=/srv/compose/wsl-ha/lakehouse/samples

k() { kubectl --context "$CTX" "$@"; }
pgp() { k -n "$CNS" get pods -l cnpg.io/cluster=car-monit-pg-ha,role=primary -o jsonpath='{.items[0].metadata.name}'; }
PGPOD=$(pgp)
psql_g() { k -n "$CNS" exec "$PGPOD" -c postgres -- psql -U postgres -d "$1" -Atc "$2" 2>&1; }

api_pod() { k -n "$NS" get pods -l app=lakehouse-api --no-headers 2>/dev/null | awk '$3=="Running"{print $1}' | head -1; }
get_status() {
  local ap; ap=$(api_pod); [ -z "$ap" ] && return 1
  k -n "$NS" exec "$ap" -- python -c "import urllib.request as u; r=u.Request('http://127.0.0.1:8080/v1/status', headers={'X-Internal-Token':'$TOKEN'}); print(u.urlopen(r, timeout=5).read().decode())" 2>/dev/null
}
total_records() {
  local ap; ap=$(api_pod); [ -z "$ap" ] && { echo 0; return 0; }
  k -n "$NS" exec -i "$ap" -- python - <<'PY' 2>/dev/null | tail -1
from lakehouse.config import Config
from pyiceberg.catalog.rest import RestCatalog
cfg = Config.load()
cat = RestCatalog(cfg.catalog.name, uri=cfg.catalog.uri, **cfg.catalog_properties())
t = cat.load_table('bronze.bronze_raw_event')
print(t.scan().to_arrow().num_rows)
PY
}
metrics() {
  local s; s=$(get_status) || { echo "0 0 0"; return; }
  printf '%s' "$s" | python3 -c "
import json,sys
try:
    d=json.load(sys.stdin)
    print(sum((d.get('committedOffsets') or {}).values()), (d.get('table') or {}).get('snapshots') or 0, (d.get('latestBatch') or {}).get('rows') or 0)
except Exception:
    print(0,0,0)"
}
produce() { # $1 file
  k -n "$CNS" exec -i kafka-ha-0 -c kafka -- /opt/kafka/bin/kafka-console-producer.sh \
    --bootstrap-server car-monit-kafka:9092 --topic "$TOPIC" \
    --property parse.key=true --property 'key.separator=|' < "$1" 2>&1 | tail -1
}
wait_deploy() { # $1 deploy, $2 want ready replicas, $3 timeout sec
  local d=$1 want=$2 t=${3:-180} i
  for i in $(seq 1 "$t"); do
    r=$(k -n "$NS" get pods -l "app=$d" --no-headers 2>/dev/null | awk '$2=="1/1" && $3=="Running"' | wc -l | tr -d ' ')
    if [ "${r:-0}" -ge "$want" ]; then echo "  $d ready=$r/$want after ${i}s"; return 0; fi
    sleep 1
  done
  echo "  $d NOT READY ($r/$want)"; return 1
}
fail_dump() {
  echo "--- dump lakehouse pods ---"; k -n "$NS" get pods -o wide --no-headers 2>&1 | tail -15
  for p in $(k -n "$NS" get pods --no-headers 2>/dev/null | awk '{print $1}' | head -3); do
    echo "--- describe $p (events) ---"; k -n "$NS" describe pod "$p" 2>&1 | grep -A8 -iE 'vents:' | tail -10
    echo "--- logs $p bootstrap/ingest/api ---"; k -n "$NS" logs "$p" --all-containers --tail=12 2>&1 | tail -15
  done
}

echo "===== 0. prepare PG iceberg database & sample events ====="
echo "pg_primary=$PGPOD"
if [ "$(psql_g postgres "select count(*) from pg_roles where rolname='iceberg'" | tr -d '\r')" = "0" ]; then
  psql_g postgres "CREATE ROLE iceberg LOGIN PASSWORD 'iceberg'" >/dev/null; echo "role iceberg created"
else echo "role iceberg exists"; fi
if [ "$(psql_g postgres "select count(*) from pg_database where datname='iceberg'" | tr -d '\r')" = "1" ]; then
  # 仓库路径从 file:// 切到 s3:// 后，旧 catalog 里表 location 仍指向本地目录；验收前重建 catalog 库，
  # 由 bootstrap 在 RustFS S3 上创建新的 bronze.bronze_raw_event（旧演示数据随 T3/T5 迁移清理）。
  psql_g postgres "DROP DATABASE iceberg WITH (FORCE)" >/dev/null && echo "database iceberg dropped for S3 warehouse re-init"
fi
psql_g postgres "CREATE DATABASE iceberg OWNER iceberg" >/dev/null; echo "database iceberg created"
psql_g iceberg "select 1" | tr -d '\r' | sed 's/^/pg_iceberg_conn=/'

mkdir -p "$SAMPLE_DIR"; chmod 777 "$SAMPLE_DIR"
rm -f "$SAMPLE_DIR"/sample3.jsonl "$SAMPLE_DIR"/kind-batch*.txt
docker run --rm -v "$SAMPLE_DIR:/samples" car-monit-lakehouse:kind sample --out /samples/sample3.jsonl --per-source 3 2>&1 | tail -1
# 每次验收重建 topic（在部署新 ingest Pod 之前完成，避免消费过程中 topic 被删导致 consumer 元数据失效）；
# 历史消息会按 earliest 被重放，必须清理才能让行数断言稳定。
k -n "$CNS" exec kafka-ha-0 -c kafka -- /opt/kafka/bin/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 \
  --delete --if-exists --topic "$TOPIC" 2>&1 | tail -1 || true
sleep 2
k -n "$CNS" exec kafka-ha-0 -c kafka -- /opt/kafka/bin/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 \
  --create --if-not-exists --topic "$TOPIC" --partitions 6 --replication-factor 3 2>&1 | tail -1
python3 - "$SAMPLE_DIR/sample3.jsonl" "$SAMPLE_DIR" <<'PY'
import json, sys, os
src, outdir = sys.argv[1], sys.argv[2]
for suffix in ('-0','-1','-2'):
    path = os.path.join(outdir, f'kind-batch{suffix[-1]}.txt')
    n = 0
    with open(src, encoding='utf-8') as r, open(path, 'w', encoding='utf-8') as w:
        for line in r:
            line = line.strip()
            if not line: continue
            rec = json.loads(line); val = rec.get('value', rec)
            if not str(val.get('eventId','')).endswith(suffix): continue
            w.write(f"k{n%12}{suffix}|" + json.dumps(val, ensure_ascii=False) + "\n"); n += 1
    print('batch', suffix, 'wrote', n)
PY

echo "===== 1. fresh namespace + common + single ====="
k delete namespace "$NS" --ignore-not-found --wait=false >/dev/null 2>&1 || true
for i in $(seq 1 60); do
  k get ns "$NS" >/dev/null 2>&1 || break
  sleep 1
done
if k get ns "$NS" >/dev/null 2>&1; then echo "namespace $NS still terminating"; exit 1; fi
k apply -f "$KDIR/50-lakehouse-common.yaml" 2>&1 | tail -8
wait_deploy rustfs 1 120 || { fail_dump; exit 1; }
k apply -f "$KDIR/50-lakehouse-single.yaml" 2>&1 | tail -4
wait_deploy lakehouse-iceberg-rest 1 180 || { fail_dump; exit 1; }
wait_deploy lakehouse-ingest 1 180 || { fail_dump; exit 1; }
wait_deploy lakehouse-api 1 180 || { fail_dump; exit 1; }
k -n "$NS" get pods,pvc --no-headers | awk '{print " ", $1, $2, $3}'
RF=$(k -n "$NS" get pods -l app=rustfs --no-headers | awk '$3=="Running"{print $1}' | head -1)
echo "rustfs_pod=$RF"; k -n "$NS" exec "$RF" -- sh -c 'ls /data 2>/dev/null | tr "\n" ","; echo' 2>/dev/null || true

echo "===== 2. produce batch1 (12 events) ====="
produce "$SAMPLE_DIR/kind-batch0.txt"
M=""; OFF=0; SNAP=0; ROWS=0
for i in $(seq 1 60); do
  read -r OFF SNAP ROWS <<< "$(metrics)"
  [ $((i % 5)) -eq 1 ] && echo "[$((i-1))s] single committed_offsets=${OFF:-0} snapshots=${SNAP:-0} rows=${ROWS:-0}"
  [ "${OFF:-0}" -ge 12 ] && break
  sleep 1
done
TOT=$(total_records); echo "single_total_records=$TOT (expect 12)"
[ "${OFF:-0}" -ge 12 ] && [ "${TOT:-0}" -eq 12 ] || { fail_dump; exit 1; }

echo "===== 3. apply HA (2 replicas each + PDB) & batch2 ====="
k apply -f "$KDIR/50-lakehouse-ha.yaml" 2>&1 | tail -4
wait_deploy lakehouse-iceberg-rest 2 240 || { fail_dump; exit 1; }
wait_deploy lakehouse-ingest 2 240 || { fail_dump; exit 1; }
wait_deploy lakehouse-api 2 240 || { fail_dump; exit 1; }
k -n "$NS" get pdb --no-headers | awk '{print "  pdb", $1, $2}'
produce "$SAMPLE_DIR/kind-batch1.txt"
for i in $(seq 1 60); do
  read -r OFF SNAP ROWS <<< "$(metrics)"
  [ $((i % 5)) -eq 1 ] && echo "[$((i-1))s] ha committed_offsets=${OFF:-0} snapshots=${SNAP:-0} rows=${ROWS:-0}"
  TOT=$(total_records)
  [ "${TOT:-0}" -ge 24 ] && break
  sleep 1
done
TOT=$(total_records); echo "ha_total_records=$TOT (expect 24)"
[ "${TOT:-0}" -eq 24 ] || { fail_dump; exit 1; }

echo "===== 4. kill one ingest pod, produce batch3, verify 36 rows & recovery ====="
VICTIM=$(k -n "$NS" get pods -l app=lakehouse-ingest --no-headers | awk '$3=="Running"{print $1}' | head -1)
echo "killing ingest pod $VICTIM"; k -n "$NS" delete pod "$VICTIM" --force --grace-period=0 2>&1 | tail -1
produce "$SAMPLE_DIR/kind-batch2.txt"
for i in $(seq 1 90); do
  TOT=$(total_records)
  [ $((i % 5)) -eq 1 ] && echo "[$((i-1))s] after_kill_ingest_total_records=$TOT"
  [ "${TOT:-0}" -ge 36 ] && break
  sleep 2
done
echo "after_kill_ingest_total_records=$TOT (expect 36)"
wait_deploy lakehouse-ingest 2 180 || { fail_dump; exit 1; }
[ "${TOT:-0}" -ge 36 ] || { fail_dump; exit 1; }

echo "===== 5. kill one api pod, verify Service still reachable ====="
APIO=$(k -n "$NS" get pods -l app=lakehouse-api --no-headers | awk '$3=="Running"{print $1}' | head -1)
ING=$(k -n "$NS" get pods -l app=lakehouse-ingest --no-headers | awk '$3=="Running"{print $1}' | head -1)
echo "killing api pod $APIO"; k -n "$NS" delete pod "$APIO" --force --grace-period=0 2>&1 | tail -1
sleep 2
code=$(k -n "$NS" exec "$ING" -- python -c "import urllib.request as u; print(u.urlopen('http://lakehouse-api:8080/healthz', timeout=5).status)" 2>/dev/null)
echo "healthz_via_service_during_api_kill=$code"
wait_deploy lakehouse-api 2 180 || { fail_dump; exit 1; }

echo "===== 6. final state ====="
k -n "$NS" get deploy,pods --no-headers 2>&1 | tail -16
read -r OFF SNAP ROWS <<< "$(metrics)"
TOT=$(total_records)
RF=$(k -n "$NS" get pods -l app=rustfs --no-headers | awk '$3=="Running"{print $1}' | head -1)
echo "rustfs_buckets=$(k -n "$NS" exec "$RF" -- sh -c 'ls /data 2>/dev/null | tr "\n" ","' 2>/dev/null)"
echo "rustfs_warehouse_files=$(k -n "$NS" exec "$RF" -- sh -c 'find /data -type f 2>/dev/null | wc -l' 2>/dev/null)"
echo "lakehouse_api_nodeport=$(k -n "$NS" get svc lakehouse-api -o jsonpath='{.spec.ports[0].nodePort}' 2>/dev/null)"
echo "final committed_offsets=${OFF:-0} snapshots=${SNAP:-0} total_records=${TOT:-0}"
if [ "${TOT:-0}" -ge 36 ] && [ "$code" = "200" ]; then echo "LAKEHOUSE_KIND_OK total_records=$TOT"; else echo "LAKEHOUSE_KIND_FAILED total_records=${TOT:-0} healthz=$code"; fi
free -m | head -2
