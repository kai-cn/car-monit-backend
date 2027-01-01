#!/usr/bin/env bash
# @description 稳态复查：端口转发服务/监听、api 错误日志尾部、CNPG 角色口令与连接、应用 Pod 状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 19:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/90b-diag-steady-state.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha

echo "===== 1. pf service & listeners ====="
echo "service=$(systemctl is-active car-monit-pf.service 2>&1)"
systemctl status car-monit-pf.service --no-pager -n 5 2>&1 | grep -E 'Active:|Main PID|CGroup|kubectl' | head -8
for port in 18080 15432 19902 19989; do
  hex=$(printf '%04X' "$port")
  grep -qi ":$hex " /proc/net/tcp && echo "$port LISTENING" || echo "$port missing"
done

echo
echo "===== 2. api error log tail ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-api --tail=400 2>&1 | grep -aE 'ERROR|Exception|Caused by' | tail -8

echo
echo "===== 3. cluster & roles & connections ====="
PRIM=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.currentPrimary}' 2>/dev/null)
kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o wide 2>&1
echo "primary=$PRIM"
kubectl --context "$CTX" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -At -c "
select 'postgres_has_pw='||(rolpassword is not null) from pg_authid where rolname='postgres';
select 'replica='||application_name||' state='||state||' sync='||sync_state from pg_stat_replication;
select coalesce(application_name,'-')||'|'||coalesce(client_addr::text,'local')||'|'||state||'|'||cnt from (select application_name, client_addr, state, count(*) cnt from pg_stat_activity where datname='traffic' group by 1,2,3) t order by 1;" 2>&1

echo
echo "===== 4. pods ====="
kubectl --context "$CTX" -n "$NS" get pods 2>&1 | grep -vE 'Completed'

echo
echo "===== 5. direct service probes from pod (no port-forward) ====="
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-api -c api -- sh -c 'wget -qO- -T 5 http://car-monit-backend:9989/captchaImage >/dev/null && echo backend_ok || echo backend_fail' 2>&1
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-backend -c backend -- sh -c 'wget -qO- -T 5 http://car-monit-api:9902/health >/dev/null && echo api_ok || echo api_fail' 2>&1
