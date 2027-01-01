#!/usr/bin/env bash
# @description 将 api/backend/flink-job 切到 Redis Sentinel（统一 Spring Data Redis + Flink MasterReplica），验证后下线旧单实例 Redis
# @author Tencent Hunyuan Hy
# @date 2027-01-02 00:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/125-cutover-redis-sentinel.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "===== 1. tag & kind load new images ====="
docker tag car-monit/flink-tools:kind car-monit/flink-tools:kind-sentinel
for img in car-monit/api:jib-faf53a8f car-monit/flink-tools:kind-sentinel; do
  echo ">>> load $img"
  kind load docker-image "$img" --name cilium-lab 2>&1 | tail -1
done

echo "===== 2. apply api/backend/flink-job with sentinel config ====="
tr -d '\r' < "$BASE/k8s/10-api.yaml" | sed 's/^  replicas: 2$/  replicas: 1/' | kubectl --context "$CTX" apply -f - 2>&1 | grep -E 'deployment|service|configured|unchanged|created'
tr -d '\r' < "$BASE/k8s/11-backend.yaml" | sed 's/^  replicas: 2$/  replicas: 1/' | kubectl --context "$CTX" apply -f - 2>&1 | grep -E 'deployment|service|configured|unchanged|created'
tr -d '\r' < "$BASE/k8s/40-flink-job.yaml" | kubectl --context "$CTX" apply -f - 2>&1 | grep -E 'deployment|configured|unchanged|created'

echo "===== 3. rollout status ====="
for d in car-monit-api car-monit-backend car-monit-flink-job; do
  echo "--- $d"
  kubectl --context "$CTX" -n "$NS" rollout status "deploy/$d" --timeout=240s 2>&1 | tail -2
done

echo "===== 4. env verification ====="
for d in car-monit-api car-monit-backend; do
  echo "--- $d redis env"
  kubectl --context "$CTX" -n "$NS" get deploy "$d" -o jsonpath='{range .spec.template.spec.containers[0].env[*]}{.name}={.value}{"\n"}{end}' 2>/dev/null | grep -iE 'REDIS' || true
done
echo "--- flink-job image/args (redis) ---"
kubectl --context "$CTX" -n "$NS" get deploy car-monit-flink-job -o jsonpath='{.spec.template.spec.containers[0].image}{"\n"}' 2>/dev/null
kubectl --context "$CTX" -n "$NS" get deploy car-monit-flink-job -o jsonpath='{range .spec.template.spec.containers[0].args[*]}{.}{"\n"}{end}' 2>/dev/null | grep -iE 'redis'

echo "===== 5. functional probes ====="
sleep 6
echo -n "backend_captcha_http="; curl -s -m 8 -o /tmp/c_cap.json -w '%{http_code}\n' http://127.0.0.1:19989/captchaImage
UUID=$(python3 -c "import json;print(json.load(open('/tmp/c_cap.json')).get('uuid',''))" 2>/dev/null)
CAPCODE=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli --raw GET "captcha_codes:$UUID" 2>/dev/null | tr -d '\r')
echo "captcha_found_in_redis_ha=$([ -n "$CAPCODE" ] && echo yes || echo no)"
echo -n "backend_login="; curl -s -m 10 -H 'Content-Type: application/json' -X POST http://127.0.0.1:19989/login -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$CAPCODE\",\"uuid\":\"$UUID\",\"rememberMe\":false}" | head -c 80; echo
INT_TOKEN=$(grep -E '^TRAFFIC_INTERNAL_TOKEN=' /srv/env/wsl-prod.env | head -1 | cut -d= -f2-)
echo -n "api_fitting="; curl -s -m 12 -H "X-Internal-Token: $INT_TOKEN" "http://127.0.0.1:19902/api/v1/internal/base/fitting/list?pageNum=1&pageSize=5" | head -c 80; echo
echo -n "front="; curl -s -m 8 -o /dev/null -w '%{http_code}\n' http://127.0.0.1:18080/

echo "===== 6. redis-ha clients & flink logs ====="
MIP=$(kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 --raw SENTINEL get-master-addr-by-name car-monit-master 2>/dev/null | head -1 | tr -d '\r')
MPOD=$(kubectl --context "$CTX" -n "$NS" get pods -o wide --no-headers | awk -v ip="$MIP" '$6==ip {print $1}')
echo "redis-ha master pod=$MPOD ip=$MIP"
kubectl --context "$CTX" -n "$NS" exec "$MPOD" -- redis-cli CLIENT LIST 2>/dev/null | tr -d '\r' | awk '{print $2, $4}' | sort | uniq -c | head -10
echo "--- flink-job redis log lines ---"
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-job --tail=80 2>&1 | grep -aiE 'redis|ERROR|Exception' | tail -6

echo "===== 7. retire old single redis (scale 0, keep pvc/service for rollback) ====="
kubectl --context "$CTX" -n "$NS" scale deploy car-monit-redis --replicas=0 2>&1
sleep 3
kubectl --context "$CTX" -n "$NS" get pods 2>&1 | grep -E 'redis' || true
