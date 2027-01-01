#!/usr/bin/env bash
# @description 检查当前 Redis 模式（自动识别 cluster/single）下应用：重启端口转发、确认 env 注入、验证验证码写入当前 Redis / 登录 / API，并抓取 backend/flink 错误
# @author Tencent Hunyuan Hy
# @date 2027-01-02 03:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/133-verify-cluster-mode.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
ENV_FILE=/srv/env/wsl-prod.env

echo "===== 1. ensure port-forward service healthy ====="
sudo systemctl restart car-monit-pf.service
sleep 10
for port in 18080 15432 19902 19989; do
  hex=$(printf '%04X' "$port")
  grep -qi ":$hex " /proc/net/tcp && echo "$port LISTENING" || echo "$port missing"
done

echo "===== 2. pods & leftover error pod cleanup ====="
kubectl --context "$CTX" -n "$NS" get pods 2>&1 | grep -E 'car-monit-api|car-monit-backend|flink|redis' | grep -vE 'Completed'
for p in $(kubectl --context "$CTX" -n "$NS" get pods --no-headers 2>/dev/null | awk '$3=="Error" {print $1}'); do
  echo "delete error pod $p"; kubectl --context "$CTX" -n "$NS" delete pod "$p" --ignore-not-found >/dev/null 2>&1 || true
done

echo "===== 3. env injected into backend/api/flink (mask secrets) ====="
for d in car-monit-api car-monit-backend; do
  echo "--- $d"
  POD=$(kubectl --context "$CTX" -n "$NS" get pods -l app=$d -o jsonpath='{.items[0].metadata.name}' 2>/dev/null)
  kubectl --context "$CTX" -n "$NS" exec "$POD" -c $( [ "$d" = "car-monit-api" ] && echo api || echo backend ) -- sh -c 'env | grep -iE "redis" | sort | sed "s/\(PASSWORD=\).*/\1***/"' 2>&1 | head -12
done
FPOD=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-job -o jsonpath='{.items[0].metadata.name}' 2>/dev/null)
echo "--- flink-job env"
kubectl --context "$CTX" -n "$NS" exec "$FPOD" -c flink-job -- sh -c 'env | grep -iE "redis" | sort | sed "s/\(PASSWORD=\).*/\1***/"' 2>&1 | head -12

MODE=$(kubectl --context "$CTX" -n "$NS" get cm redis-client-config -o jsonpath='{.data.SPRING_DATA_REDIS_CLUSTER_NODES}' 2>/dev/null | tr -d '\r\n')
if [ -n "$MODE" ]; then MODE=cluster; else MODE=single; fi
echo "===== 4. probes (mode=$MODE) ====="
echo -n "backend_captcha="; curl -s -m 10 -o /tmp/vc_cap.json -w '%{http_code}\n' http://127.0.0.1:19989/captchaImage
UUID=$(python3 -c "import json;print(json.load(open('/tmp/vc_cap.json')).get('uuid',''))" 2>/dev/null)
if [ "$MODE" = "cluster" ]; then
  RAW=$(kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --raw GET captcha_codes:$UUID" 2>/dev/null | tr -d '\r')
else
  RAW=$(kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --raw GET captcha_codes:$UUID" 2>/dev/null | tr -d '\r')
fi
CODE=$(echo "$RAW" | tr -d '"')
echo "captcha_in_$MODE=[$CODE]"
echo -n "backend_login="; curl -s -m 10 -H 'Content-Type: application/json' -X POST http://127.0.0.1:19989/login -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$CODE\",\"uuid\":\"$UUID\",\"rememberMe\":false}" | head -c 100; echo
INT_TOKEN=$(grep -E '^TRAFFIC_INTERNAL_TOKEN=' "$ENV_FILE" | head -1 | cut -d= -f2-)
echo -n "api_fitting="; curl -s -m 12 -H "X-Internal-Token: $INT_TOKEN" "http://127.0.0.1:19902/api/v1/internal/base/fitting/list?pageNum=1&pageSize=5" | head -c 100; echo
echo -n "front="; curl -s -m 8 -o /dev/null -w '%{http_code}\n' http://127.0.0.1:18080/

echo "===== 5. redis topology ====="
if [ "$MODE" = "cluster" ]; then
  kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw CLUSTER INFO' 2>/dev/null | tr -d '\r' | grep -E 'cluster_state|cluster_known_nodes|cluster_size'
  kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw DBSIZE' 2>/dev/null | tr -d '\r' | xargs -I{} echo "node0_dbsize={}"
else
  kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw DBSIZE' 2>/dev/null | tr -d '\r' | xargs -I{} echo "single_dbsize={}"
  kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw INFO persistence' 2>/dev/null | tr -d '\r' | grep -E 'aof_enabled|rdb_last_bgsave_status'
fi

echo "===== 6. backend/flink error scan ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-backend --tail=300 2>&1 | grep -aE 'ERROR|Exception|Caused by' | grep -avE '验证码|Captcha' | tail -8 || true
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-job --tail=300 2>&1 | grep -aiE 'ERROR|Exception' | grep -avE 'GET_TELEMETRY|UnsupportedVersion|deprecated' | tail -8 || true

