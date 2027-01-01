#!/usr/bin/env bash
# @description 重启 flink-cdc Deployment（此前因 superuser 口令失效启动即崩溃），确认恢复 Running 并重新写入 outbox 处理
# @author Tencent Hunyuan Hy
# @date 2027-01-01 18:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/88c-restart-flink-cdc.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

kubectl --context "$CTX" -n "$NS" rollout restart deploy/car-monit-flink-cdc 2>&1
kubectl --context "$CTX" -n "$NS" rollout status deploy/car-monit-flink-cdc --timeout=180s 2>&1
echo "--- pods ---"
kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-cdc -o wide 2>&1
echo "--- logs tail ---"
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-cdc --tail=8 2>&1
echo "--- cnpg connections ---"
PRIM=$(kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.currentPrimary}' 2>/dev/null)
kubectl --context "$CTX" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -At -c "select coalesce(application_name,'-')||'|'||coalesce(client_addr::text,'local')||'|'||state||'|'||cnt from (select application_name, client_addr, state, count(*) cnt from pg_stat_activity where datname='traffic' group by 1,2,3) t order by 1;" 2>&1
