#!/usr/bin/env bash
# @description 修复 postgres 超级用户口令（CNPG bootstrap 后 pg_authid 中 postgres 无口令）：用 psql 变量安全注入 env 密码执行 ALTER ROLE，并验证 TCP 认证
# @author Tencent Hunyuan Hy
# @date 2027-01-01 14:58:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/76i-fix-superuser-password.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha
ENV_FILE=/srv/env/wsl-prod.env

PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' "$ENV_FILE" | head -1 | cut -d= -f2-)
if [ -z "$PGPW" ]; then
  echo "ERROR: password not found in $ENV_FILE"
  exit 1
fi

echo "===== 1. operator logs about superuser/password (last 15m) ====="
kubectl --context "$CTX" -n cnpg-system logs deploy/cnpg-controller-manager --since=15m 2>&1 | grep -iE 'superuser|password' | tail -10

echo
echo "===== 2. ALTER ROLE postgres (password via psql var, not echoed) ====="
# NOTE: 用 psql 变量 :'pw' 做 SQL 字面量转义，避免密码含特殊字符破坏语句；-f - 走 stdin 才支持变量插值
kubectl --context "$CTX" -n "$NS" exec -i "$CL-1" -c postgres -- \
  psql -U postgres -v ON_ERROR_STOP=1 -v pw="$PGPW" -f - <<'SQL'
ALTER ROLE postgres WITH PASSWORD :'pw';
SQL

echo
echo "===== 3. verify role password present ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- psql -U postgres -At -c "select 'postgres_has_pw='||(rolpassword is not null) from pg_authid where rolname='postgres';" 2>&1

echo
echo "===== 4. verify superuser TCP auth via -rw service ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$PGPW" psql -h "$CL-rw" -U postgres -d traffic -At -c "select 'superuser_rw_ok';" 2>&1

echo
echo "===== 5. verify app user auth via -rw and -ro ====="
APPUSER=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.username}' | base64 -d)
APPPASS=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.password}' | base64 -d)
APPDB=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.dbname}' | base64 -d)
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$APPPASS" psql -h "$CL-rw" -U "$APPUSER" -d "$APPDB" -At -c "select 'app_rw_ok count='||count(*) from ha_probe;" 2>&1
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$APPPASS" psql -h "$CL-ro" -U "$APPUSER" -d "$APPDB" -At -c "select 'app_ro_ok latest='||note from ha_probe order by id desc limit 1;" 2>&1
unset PGPW APPUSER APPPASS APPDB
