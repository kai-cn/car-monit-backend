#!/usr/bin/env bash
# @description search-sync trail topic 保留期延长到 24h 后重跑 produce 1 万轨迹，重建 ES 索引
# @author Tencent Hunyuan Hy
# @date 2027-01-01 08:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/66-reproduce-for-es.sh
set -u
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "== extend search-sync topics retention to 24h =="
for t in search-sync-v2-trail search-sync-v2-flow search-sync-v2-fee; do
  kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- \
    /opt/kafka/bin/kafka-configs.sh --bootstrap-server car-monit-kafka:9092 \
    --alter --topic "$t" --add-config retention.ms=86400000 2>/dev/null | tail -1
done

echo
echo "== re-run produce 10k =="
kubectl --context "$CTX" -n car-monit delete job car-monit-simulator-10k --ignore-not-found >/dev/null 2>&1 || true
kubectl --context "$CTX" apply -f "$BASE/k8s/43-simulator-job.yaml"
kubectl --context "$CTX" -n car-monit wait --for=condition=complete job/car-monit-simulator-10k --timeout=600s
POD=$(kubectl --context "$CTX" -n car-monit get pods -l app=car-monit-simulator-10k -o name | head -1 | cut -d/ -f2)
kubectl --context "$CTX" -n car-monit logs "$POD" 2>&1 | grep -aE '模拟结束|trips=' | tail -2 | cut -c1-200

echo
echo "== wait ES docs rebuild =="
es_docs=0
for i in $(seq 1 40); do
  es_docs=$(kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/trail-fitting-v2-*/_count'" 2>/dev/null | python3 -c "import json,sys;print(json.load(sys.stdin).get('count',0))" 2>/dev/null || echo 0)
  echo "[poll $i] es_docs=$es_docs"
  [ "${es_docs:-0}" -ge 10000 ] && break
  sleep 12
done

echo
echo "== final counts =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -Atc "select 'pg_trails',count(*) from jl_data01.zdata_trail_fitting union all select 'outbox_pending',count(*) from jl_data01.search_sync_outbox where status=0 union all select 'outbox_total',count(*) from jl_data01.search_sync_outbox"
echo "es_docs=$es_docs"
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-api 19902:9902 >/tmp/pf-api.log 2>&1 &
PFA=$!
sleep 4
echo -n "api /base/fitting/list => "; curl -sS -m 15 -o /tmp/f_fit.json -w 'HTTP=%{http_code} ' -H "X-Internal-Token: $(grep -E '^TRAFFIC_INTERNAL_TOKEN=' /srv/env/wsl-prod.env | cut -d= -f2-)" "http://127.0.0.1:19902/api/v1/internal/base/fitting/list?pageNum=1&pageSize=5"; python3 -c "import json;d=json.load(open('/tmp/f_fit.json'));print('code=',d.get('code'),'total=',d.get('total'))" 2>/dev/null || head -c 100 /tmp/f_fit.json
kill $PFA 2>/dev/null || true
free -h | head -2
