#!/usr/bin/env bash
# @description 应用 HA/生产化配置：api/backend 扩 2 副本、Redis/ES 持久化、PDB、备份 CronJob，并重放 ES 索引与触发一次手动备份
# @author Tencent Hunyuan Hy
# @date 2027-01-01 07:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/63-ha-apply.sh
# @dependencies 集群恢复完成；search-sync-v2-* topic 数据仍在保留期内
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "== apply manifests =="
kubectl --context "$CTX" apply -f "$BASE/k8s/10-api.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/11-backend.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/21-redis.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/23-es.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/24-front.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/60-ha.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/65-pg-backup.yaml"

echo
echo "== reset search-sync group to earliest (ES 已切 PVC 清空，重放重建索引) =="
kubectl --context "$CTX" -n car-monit scale deployment/car-monit-flink-search-sync --replicas=0
sleep 5
for t in search-sync-v2-flow search-sync-v2-fee search-sync-v2-trail; do
  kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- \
    /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server car-monit-kafka:9092 \
    --group flink-search-sync-kind --topic "$t" --reset-offsets --to-earliest --execute || true
done
kubectl --context "$CTX" -n car-monit scale deployment/car-monit-flink-search-sync --replicas=1

echo
echo "== wait rollouts =="
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-api --timeout=420s
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-backend --timeout=420s
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-redis --timeout=180s
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-es --timeout=420s
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-front --timeout=180s

echo
echo "== wait ES replay =="
for i in $(seq 1 30); do
  cnt=$(kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/trail-fitting-v2-*/_count'" 2>/dev/null | python3 -c "import json,sys;print(json.load(sys.stdin).get('count',0))" 2>/dev/null || echo 0)
  echo "[poll $i] es_docs=$cnt"
  [ "${cnt:-0}" -ge 10000 ] && break
  sleep 12
done

echo
echo "== trigger manual pg backup =="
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
echo -n "api /base/vehicleweight/list => "; curl -sS -m 8 -o /tmp/f_list.json -w 'HTTP=%{http_code} ' http://127.0.0.1:19902/base/vehicleweight/list; python3 -c "import json;d=json.load(open('/tmp/f_list.json'));print('code=',d.get('code'),'total=',d.get('total'))" 2>/dev/null || head -c 80 /tmp/f_list.json
kill $PFF $PFA 2>/dev/null || true

echo
echo "== pods =="
kubectl --context "$CTX" -n car-monit get pods -o wide --no-headers | awk '{printf "%s %s %s %s\n",$1,$2,$3,$7}'
echo
echo "== pdb =="
kubectl --context "$CTX" -n car-monit get pdb
free -h | head -2
