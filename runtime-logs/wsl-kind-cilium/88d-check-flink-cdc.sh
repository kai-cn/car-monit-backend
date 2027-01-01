#!/usr/bin/env bash
# @description 等待并确认 flink-cdc 新 Pod 稳定运行且已连接 CNPG，清理残留 Terminating Pod
# @author Tencent Hunyuan Hy
# @date 2027-01-01 18:38:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/88d-check-flink-cdc.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
sleep 12
echo "=== pods ==="
kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-cdc -o wide 2>&1
echo "=== force delete terminating leftovers ==="
for p in $(kubectl --context "$CTX" -n "$NS" get pods --no-headers 2>/dev/null | grep Terminating | awk '{print $1}'); do
  echo "delete $p"
  kubectl --context "$CTX" -n "$NS" delete pod "$p" --force --grace-period=0 2>&1
done
echo "=== cdc log key lines ==="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-cdc --tail=40 2>&1 | grep -iE 'Outbox|ERROR|Exception|CdcCapture|started|已启动' | tail -10
echo "=== cnpg connections ==="
PRIM=$(kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.currentPrimary}' 2>/dev/null)
kubectl --context "$CTX" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -At -c "select coalesce(application_name,'-')||'|'||coalesce(client_addr::text,'local')||'|'||state||'|'||cnt from (select application_name, client_addr, state, count(*) cnt from pg_stat_activity where datname='traffic' group by 1,2,3) t order by 1;" 2>&1
