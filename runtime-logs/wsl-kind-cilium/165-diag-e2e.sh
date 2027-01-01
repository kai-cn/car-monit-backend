#!/usr/bin/env bash
# @description 诊断端到端注入结果：列出 Redis 全部键、TM 在注入时间窗口的日志（raw sink / DLQ / redis sink）、
#              并核对 raw ODS 表与 outbox 中该 big_id/车牌的行数。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 09:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/165-diag-e2e.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
PG_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha,role=primary -o jsonpath='{.items[0].metadata.name}')
TM_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=taskmanager --no-headers | awk '$3=="Running"{print $1; exit}')

echo "===== 1. redis keys (sample 60) ====="
kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c \
  "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --scan --pattern '*' 2>/dev/null" 2>/dev/null | tr -d '\r' | head -60

echo "===== 2. TM log around injection ====="
kubectl --context "$CTX" -n "$NS" logs "$TM_POD" -c taskmanager 2>&1 \
  | grep -aE '16:11:4[0-9]|16:11:5[0-9]|16:12:0|16:12:1' | grep -aiE 'raw|DLQ|dlq|sink|redis|错误|异常|ERROR|WARN|skip|跳过|拒绝|reject|999900001|赣A9T002' | tail -40

echo "===== 3. PG checks ====="
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
  psql -U postgres -d traffic -Atc "select 'raw_big_id', count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode where big_id=999900001" 2>&1
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
  psql -U postgres -d traffic -Atc "select 'raw_plate', count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode where plate='赣A9T002'" 2>&1
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
  psql -U postgres -d traffic -Atc "select 'outbox_plate', count(*) from jl_data01.search_sync_outbox where payload::text like '%赣A9T002%'" 2>&1
