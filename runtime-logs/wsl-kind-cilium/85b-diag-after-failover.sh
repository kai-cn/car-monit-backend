#!/usr/bin/env bash
# @description 故障切换后诊断：Pod 状态、端口转发服务、应用日志尾部、CNPG 连接与复制
# @author Tencent Hunyuan Hy
# @date 2027-01-01 17:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/85b-diag-after-failover.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. pods ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'NAME|api|backend|flink|pg-ha|front'

echo
echo "===== 2. cluster ====="
kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o wide 2>&1
for s in car-monit-pg-ha-rw car-monit-pg-ha-ro; do
  echo -n "$s -> "
  kubectl --context "$CTX" -n "$NS" get endpoints "$s" -o jsonpath='{range .subsets[*]}{range .addresses[*]}{.ip}:{.targetRef.name}{" "}{end}{end}{"\n"}' 2>&1
done

echo
echo "===== 3. port-forward service ====="
echo "service=$(systemctl is-active car-monit-pf.service 2>&1)"
for port in 18080 15432 19902 19989; do
  hex=$(printf '%04X' "$port")
  grep -qi ":$hex " /proc/net/tcp && echo "$port LISTENING" || echo "$port missing"
done
ss -ltnp 2>/dev/null | grep -E '18080|15432|19902|19989' || true

echo
echo "===== 4. backend/api logs tail (errors) ====="
for d in car-monit-backend car-monit-api; do
  echo "--- $d"
  kubectl --context "$CTX" -n "$NS" logs "deploy/$d" --tail=30 2>&1 | grep -iE 'error|exception|fail|refused|timeout|closed' | tail -12
done

echo
echo "===== 5. cnpg connections ====="
PRIM=$(kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.currentPrimary}' 2>/dev/null)
echo "primary=$PRIM"
kubectl --context "$CTX" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -At -c "
select 'replica='||application_name||' state='||state||' sync='||sync_state from pg_stat_replication;
select coalesce(application_name,'-')||'|'||coalesce(client_addr::text,'local')||'|'||state||'|'||cnt from (select application_name, client_addr, state, count(*) cnt from pg_stat_activity where datname='traffic' group by 1,2,3) t order by 1;" 2>&1

echo
echo "===== 6. direct probes from WSL ====="
for u in "http://127.0.0.1:18080/" "http://127.0.0.1:19989/captchaImage" "http://127.0.0.1:19902/health"; do
  code=$(curl -s -m 6 -o /dev/null -w '%{http_code}' "$u" 2>&1)
  echo "$u => $code"
done

echo
echo "===== 7. service endpoints for api/backend ====="
for s in car-monit-api car-monit-backend; do
  echo -n "$s -> "
  kubectl --context "$CTX" -n "$NS" get endpoints "$s" -o jsonpath='{range .subsets[*]}{range .addresses[*]}{.ip}:{.targetRef.name}{" "}{end}{end}{"\n"}' 2>&1
done
