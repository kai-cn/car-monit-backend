#!/usr/bin/env bash
# @description 查看 PG 实例容器日志头部与 initdb 产物，确认 superuser 密码在 bootstrap 时是否被设置
# @author Tencent Hunyuan Hy
# @date 2027-01-01 14:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/76e-pg-initdb-log.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha

echo "===== postgres container logs (head 60) ====="
kubectl --context "$CTX" -n "$NS" logs "$CL-1" -c postgres 2>&1 | head -60

echo
echo "===== initdb logs in pod ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- sh -c 'find /var/lib/postgresql -maxdepth 3 -name "*.log" -o -maxdepth 3 -name "initdb*" 2>/dev/null | head -20' 2>&1

echo
echo "===== pgdata dir listing ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- sh -c 'ls -la /var/lib/postgresql/data/pgdata | head -30' 2>&1

echo
echo "===== env file keys containing PASSWORD (names only) + lengths ====="
grep -E 'PASSWORD|PG' /srv/env/wsl-prod.env 2>/dev/null | sed 's/=.*//' | head -20
grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' /srv/env/wsl-prod.env 2>/dev/null | head -1 | cut -d= -f2- | wc -c

echo
echo "===== operator manager logs grep superuser since pod start ====="
kubectl --context "$CTX" -n cnpg-system logs deploy/cnpg-controller-manager --since=20m 2>&1 | grep -i -E 'superuser|secret' | tail -15
