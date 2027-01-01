#!/usr/bin/env bash
# @description 检查修复后应用 Pod 状态、镜像分布与 CNPG 连接
# @author Tencent Hunyuan Hy
# @date 2027-01-01 16:28:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/83b-check-after-fix.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== pods (car-monit apps) ====="
kubectl --context "$CTX" -n "$NS" get pods --no-headers 2>&1 | awk '{print $1" "$2" "$3" "$4" "$6"}' | grep -E 'api|backend|flink|pg-ha|front' 

echo
echo "===== node image counts for car-monit ====="
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  c=$(docker exec "$n" crictl images 2>/dev/null | grep -c 'car-monit/')
  echo "$n: car-monit images=$c"
done

echo
echo "===== cnpg connections ====="
kubectl --context "$CTX" -n "$NS" exec car-monit-pg-ha-1 -c postgres -- psql -U postgres -d traffic -At -c "select coalesce(application_name,'-')||'|'||coalesce(client_addr::text,'local')||'|'||state||'|'||cnt from (select application_name, client_addr, state, count(*) cnt from pg_stat_activity where datname='traffic' group by 1,2,3) t order by 1;" 2>&1

echo
echo "===== services endpoints ====="
for s in car-monit-pg-ha-rw car-monit-pg-ha-ro car-monit-api car-monit-backend; do
  echo -n "$s -> "
  kubectl --context "$CTX" -n "$NS" get endpoints "$s" -o jsonpath='{range .subsets[*]}{range .addresses[*]}{.ip}:{.targetRef.name}{" "}{end}{end}{"\n"}' 2>&1
done
