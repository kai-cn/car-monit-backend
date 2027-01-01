#!/usr/bin/env bash
# @description ES 重放修复：彻底停止 SearchSync → 校验 offset 归零 → 重启消费 → 等待 ES 文档重建 → 复测 api
# @author Tencent Hunyuan Hy
# @date 2027-01-01 08:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/64-es-replay-fix.sh
set -u
CTX=kind-cilium-lab

echo "== stop search-sync completely =="
kubectl --context "$CTX" -n car-monit scale deployment/car-monit-flink-search-sync --replicas=0
kubectl --context "$CTX" -n car-monit wait --for=delete pod -l app=car-monit-flink-search-sync --timeout=180s 2>/dev/null || true
sleep 5

echo "== reset offsets to earliest (verify NEW-OFFSET=0) =="
for t in search-sync-v2-flow search-sync-v2-fee search-sync-v2-trail search-sync-v2-dlq; do
  echo "--- $t"
  kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- \
    /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server car-monit-kafka:9092 \
    --group flink-search-sync-kind --topic "$t" --reset-offsets --to-earliest --execute 2>/dev/null | tail -6
done

echo
echo "== start search-sync =="
kubectl --context "$CTX" -n car-monit scale deployment/car-monit-flink-search-sync --replicas=1
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-flink-search-sync --timeout=180s || true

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
echo "== search-sync errors =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-flink-search-sync --tail=600 2>&1 | grep -aE 'ERROR|Exception' | sed -E 's/^.*(ERROR|Exception)/\1/' | cut -c1-160 | sort | uniq -c | sort -rn | head -5

echo
echo "== re-smoke api (pods should be ready now) =="
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-api 19902:9902 >/tmp/pf-api.log 2>&1 &
PFA=$!
sleep 4
echo -n "api /base/vehicleweight/list => "; curl -sS -m 15 -o /tmp/api_vw.json -w 'HTTP=%{http_code} ' http://127.0.0.1:19902/base/vehicleweight/list; python3 -c "import json;d=json.load(open('/tmp/api_vw.json'));print('code=',d.get('code'),'total=',d.get('total'))" 2>/dev/null || head -c 100 /tmp/api_vw.json
kill $PFA 2>/dev/null || true
free -h | head -2
