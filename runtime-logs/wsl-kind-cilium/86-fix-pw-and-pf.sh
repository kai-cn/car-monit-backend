#!/usr/bin/env bash
# @description 复测 superuser 口令在新主库上能否持久存在（ALTER 后观察 40s 是否被重置），并诊断端口转发循环立即退出的原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 17:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/86-fix-pw-and-pf.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha
PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' /srv/env/wsl-prod.env | head -1 | cut -d= -f2-)
PRIM=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.currentPrimary}' 2>/dev/null)
echo "primary=$PRIM"

echo
echo "===== A. superuser password persistence test ====="
kubectl --context "$CTX" -n "$NS" exec -i "$PRIM" -c postgres -- \
  psql -U postgres -v ON_ERROR_STOP=1 -v pw="$PGPW" -f - <<'SQL'
ALTER ROLE postgres WITH PASSWORD :'pw';
SQL
echo "after_alter: $(kubectl --context "$CTX" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -At -c "select 'has_pw='||(rolpassword is not null) from pg_authid where rolname='postgres';" 2>&1)"
echo "replica_state: $(kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- psql -U postgres -d traffic -At -c "select 'has_pw='||(rolpassword is not null) from pg_authid where rolname='postgres';" 2>&1)"
echo "waiting 40s to see if password is reset..."
sleep 40
echo "after_40s: $(kubectl --context "$CTX" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -At -c "select 'has_pw='||(rolpassword is not null) from pg_authid where rolname='postgres';" 2>&1)"
kubectl --context "$CTX" -n "$NS" exec "$PRIM" -c postgres -- env PGPASSWORD="$PGPW" psql -h "$CL-rw" -U postgres -d traffic -At -c "select 'rw_postgres_ok';" 2>&1

echo
echo "===== B. port-forward diagnosis ====="
echo "--- listeners (ss) ---"
ss -ltn 2>/dev/null | grep -E '18080|15432|19902|19989' || echo "(none)"
echo "--- pf processes ---"
ps -ef | grep -E 'kubectl.*port-forward' | grep -v grep | sed 's/.*port-forward/port-forward/' | head -8 || true
echo "--- manual foreground test of front forward (5s timeout) ---"
timeout 5 kubectl --context "$CTX" -n "$NS" port-forward svc/car-monit-front 18080:80 2>&1 | head -5
echo "--- manual foreground test of backend forward (5s timeout) ---"
timeout 5 kubectl --context "$CTX" -n "$NS" port-forward svc/car-monit-backend 19989:9989 2>&1 | head -5
echo "--- systemd exec env check ---"
systemctl show car-monit-pf.service -p User -p Environment -p ExecStart 2>&1
