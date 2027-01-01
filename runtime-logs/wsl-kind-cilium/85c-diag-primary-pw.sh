#!/usr/bin/env bash
# @description 排查故障切换后新主库 postgres 口令失效原因：检查新主/旧主角色口令、TCP 认证、operator 日志与端口转发进程
# @author Tencent Hunyuan Hy
# @date 2027-01-01 17:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/85c-diag-primary-pw.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha
PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' /srv/env/wsl-prod.env | head -1 | cut -d= -f2-)

echo "===== 1. roles on new primary (-2) and replica (-1) ====="
for p in "$CL-2" "$CL-1"; do
  echo "--- $p"
  kubectl --context "$CTX" -n "$NS" exec "$p" -c postgres -- psql -U postgres -d traffic -At -c "select 'role='||rolname||' has_pw='||(rolpassword is not null) from pg_authid where rolname in ('postgres','app') order by 1; select 'in_recovery='||pg_is_in_recovery();" 2>&1
done

echo
echo "===== 2. TCP auth on new primary (-2) local socket ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-2" -c postgres -- env PGPASSWORD="$PGPW" psql -h 127.0.0.1 -U postgres -d traffic -At -c "select 'tcp_pw_ok';" 2>&1
APPUSER=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.username}' | base64 -d)
APPPASS=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.password}' | base64 -d)
APPDB=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.dbname}' | base64 -d)
kubectl --context "$CTX" -n "$NS" exec "$CL-2" -c postgres -- env PGPASSWORD="$APPPASS" psql -h 127.0.0.1 -U "$APPUSER" -d "$APPDB" -At -c "select 'app_pw_ok';" 2>&1

echo
echo "===== 3. can primary connect via -rw service as postgres ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-2" -c postgres -- env PGPASSWORD="$PGPW" psql -h "$CL-rw" -U postgres -d traffic -At -c "select 'rw_postgres_ok';" 2>&1

echo
echo "===== 4. operator logs (since 10m) ====="
kubectl --context "$CTX" -n cnpg-system logs deploy/cnpg-controller-manager --since=10m 2>&1 | grep -iE 'password|superuser|secret|primary|failover|promot' | tail -25

echo
echo "===== 5. pf service processes / journal ====="
systemctl status car-monit-pf.service --no-pager -n 12 2>&1 | tail -16
ps -ef | grep -E 'kubectl.*port-forward' | grep -v grep | wc -l
journalctl -u car-monit-pf.service -n 20 --no-pager 2>&1 | tail -20
