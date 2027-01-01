#!/usr/bin/env bash
# @description 排查 flink-job 的 RedisLiveTrailSink 是否已通过 Sentinel 建立连接：检查 flink 全量日志、sentinel/redis 客户端、Kafka lag
# @author Tencent Hunyuan Hy
# @date 2027-01-02 01:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/127-diag-flink-sink-sentinel.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. flink-job pod status & restarts ====="
kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-job -o wide 2>&1
FIP=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-job -o jsonpath='{.items[0].status.podIP}' 2>/dev/null)
echo "flink_job_ip=$FIP"

echo "===== 2. flink-job logs: redis/sentinel/exception/warn ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-job --tail=800 2>&1 | grep -aiE 'redis|sentinel|exception|error|warn|failed' | grep -avE 'GET_TELEMETRY|UnsupportedVersion' | tail -20

echo "===== 3. clients on redis master & sentinels ====="
MIP=$(kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 --raw SENTINEL get-master-addr-by-name car-monit-master 2>/dev/null | head -1 | tr -d '\r')
MPOD=$(kubectl --context "$CTX" -n "$NS" get pods -o wide --no-headers | awk -v ip="$MIP" '$6==ip {print $1}')
echo "master=$MPOD ip=$MIP"
echo "--- master clients from flink ip? ---"
kubectl --context "$CTX" -n "$NS" exec "$MPOD" -- redis-cli CLIENT LIST 2>/dev/null | tr -d '\r' | grep -c "$FIP" || true
echo "--- sentinel-0 clients ---"
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 CLIENT LIST 2>/dev/null | tr -d '\r' | awk '{print $2}' | sort | uniq -c

echo "===== 4. kafka consumer lag ====="
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server car-monit-kafka:9092 --describe --group flink-trail-kind-opt3-v1 2>/dev/null | head -6

echo "===== 5. recent trail keys in redis-ha (top keys by scan pattern) ====="
kubectl --context "$CTX" -n "$NS" exec "$MPOD" -- sh -c "redis-cli --scan --pattern 'trail:live:*' | wc -l" 2>/dev/null | tr -d '\r'
