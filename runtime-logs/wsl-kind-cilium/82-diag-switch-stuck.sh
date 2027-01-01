#!/usr/bin/env bash
# @description 排查切换后 api/flink-cdc 新 Pod 长时间 ContainerCreating 与旧 Pod 卡 Terminating，以及 CNPG 连接概况
# @author Tencent Hunyuan Hy
# @date 2027-01-01 16:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/82-diag-switch-stuck.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. api / cdc pods ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'NAME|api|cdc'

echo
echo "===== 2. describe stuck pods (events) ====="
for p in $(kubectl --context "$CTX" -n "$NS" get pods --no-headers 2>/dev/null | grep -E 'ContainerCreating|Terminating|Pending' | awk '{print $1}'); do
  echo "--- $p"
  kubectl --context "$CTX" -n "$NS" describe pod "$p" 2>&1 | sed -n '/Events:/,$p' | tail -10
done

echo
echo "===== 3. nodes ====="
kubectl --context "$CTX" get nodes -o wide 2>&1
kubectl --context "$CTX" get nodes -o jsonpath='{range .items[*]}{.metadata.name}: {range .status.conditions[*]}{.type}={.status} {end}{"\n"}{end}' 2>&1

echo
echo "===== 4. cilium pods ====="
kubectl --context "$CTX" -n kube-system get pods -o wide 2>&1 | grep -iE 'NAME|cilium' | head -12

echo
echo "===== 5. cnpg cluster & endpoints ====="
kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o wide 2>&1
for s in car-monit-pg-ha-rw car-monit-pg-ha-ro; do
  echo -n "$s -> "
  kubectl --context "$CTX" -n "$NS" get endpoints "$s" -o jsonpath='{range .subsets[*]}{range .addresses[*]}{.ip}:{.targetRef.name}{" "}{end}{end}{"\n"}' 2>&1
done

echo
echo "===== 6. cnpg connections ====="
kubectl --context "$CTX" -n "$NS" exec car-monit-pg-ha-1 -c postgres -- psql -U postgres -d traffic -At -c "
select coalesce(application_name,'-')||' | '||coalesce(client_addr::text,'local')||' | '||state||' | '||cnt
from (select application_name, client_addr, state, count(*) cnt from pg_stat_activity where datname='traffic' group by 1,2,3) t order by 1;" 2>&1

echo
echo "===== 7. recent events in ns ====="
kubectl --context "$CTX" -n "$NS" get events --sort-by=.lastTimestamp 2>&1 | tail -15

echo
echo "===== 8. memory ====="
free -h | head -2
