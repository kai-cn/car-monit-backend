#!/usr/bin/env bash
# @description 查看 TM 日志中 Redis 实时轨迹 Sink 的初始化与写入记录，以及 redis.live.* 指标，确认 Redis 分支是否启用
# @author Tencent Hunyuan Hy
# @date 2027-01-02 09:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/166-check-redis-sink.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
TM_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=taskmanager --no-headers | awk '$3=="Running"{print $1; exit}')
echo "tm_pod=$TM_POD"
kubectl --context "$CTX" -n "$NS" logs "$TM_POD" -c taskmanager --since=30m 2>&1 | grep -aiE 'redislive|redis-live|redis\.live|RedisLive|Redis 实时|实时轨迹|redis' | grep -av 'GET_TELEMETRY' | tail -30
echo "===== job config (redis.*) ====="
LEADER=$(kubectl --context "$CTX" -n "$NS" get cm car-monit-flink-cluster-config-map \
  -o go-template='{{index .data "org.apache.flink.k8s.leader.restserver"}}' 2>/dev/null | sed -E 's#.*http://([^:]+):.*#\1#')
JPOD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager -o wide --no-headers | awk -v ip="$LEADER" '$6==ip {print $1}')
echo "jm=$JPOD"
kubectl --context "$CTX" -n "$NS" logs "$JPOD" -c jobmanager --since=60m 2>&1 | grep -aiE 'redis\.|TRAIL_REDIS|配置 redis' | tail -20
