#!/usr/bin/env bash
# @description HA 收尾：应用修正后的 front 打散策略、等待 ES 重放完成、触发手动备份并冒烟
# @author Tencent Hunyuan Hy
# @date 2027-01-01 08:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/63b-ha-finish.sh
set -u
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "== apply fixed front spread =="
kubectl --context "$CTX" apply -f "$BASE/k8s/24-front.yaml"
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-front --timeout=240s

echo
echo "== ensure search-sync trail offsets reset =="
kubectl --context "$CTX" -n car-monit scale deployment/car-monit-flink-search-sync --replicas=0
sleep 5
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- \
  /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server car-monit-kafka:9092 \
  --group flink-search-sync-kind --topic search-sync-v2-trail --reset-offsets --to-earliest --execute
kubectl --context "$CTX" -n car-monit scale deployment/car-monit-flink-search-sync --replicas=1
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-flink-search-sync --timeout=180s || true

echo
echo "== wait ES replay =="
es_docs=0
for i in $(seq 1 40); do
  es_docs=$(kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/trail-fitting-v2-*/_count'" 2>/dev/null | python3 -c "import json,sys;print(json.load(sys.stdin).get('count',0))" 2>/dev/null || echo 0)
  echo "[poll $i] es_docs=$es_docs"
  [ "${es_docs:-0}" -ge 10000 ] && break
  sleep 12
done

echo
echo "== manual pg backup =="
kubectl --context "$CTX" -n car-monit delete job car-monit-pg-backup-manual --ignore-not-found >/dev/null 2>&1 || true
kubectl --context "$CTX" -n car-monit create job --from=cronjob/car-monit-pg-backup car-monit-pg-backup-manual >/dev/null
kubectl --context "$CTX" -n car-monit wait --for=condition=complete job/car-monit-pg-backup-manual --timeout=600s
kubectl --context "$CTX" -n car-monit logs job/car-monit-pg-backup-manual | tail -6

echo
echo "== smoke =="
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-front 18080:80 >/tmp/pf-front.log 2>&1 &
PFF=$!
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-api 19902:9902 >/tmp/pf-api.log 2>&1 &
PFA=$!
sleep 4
echo -n "front /prod-api/captchaImage => "; curl -sS -m 8 -o /tmp/f_cap.json -w 'HTTP=%{http_code} ' http://127.0.0.1:18080/prod-api/captchaImage; head -c 60 /tmp/f_cap.json; echo
echo -n "front /prod-api/getInfo no token => "; curl -sS -m 8 -o /tmp/f_info.json -w 'HTTP=%{http_code} ' http://127.0.0.1:18080/prod-api/getInfo; head -c 90 /tmp/f_info.json; echo
echo -n "api /base/vehicleweight/list => "; curl -sS -m 8 -o /tmp/f_list.json -w 'HTTP=%{http_code} ' http://127.0.0.1:19902/base/vehicleweight/list; python3 -c "import json;d=json.load(open('/tmp/f_list.json'));print('code=',d.get('code'),'total=',d.get('total'))" 2>/dev/null || head -c 80 /tmp/f_list.json
kill $PFF $PFA 2>/dev/null || true

echo
echo "== pods & pdb =="
kubectl --context "$CTX" -n car-monit get pods -o wide --no-headers | awk '{printf "%s %s %s %s\n",$1,$2,$3,$7}'
kubectl --context "$CTX" -n car-monit get pdb --no-headers
free -h | head -2
