#!/usr/bin/env bash
# @description 修复 CNPG superuser 口令：从 /srv/env/wsl-prod.env 重新注入 Secret（此前被 70-cnpg.yaml 占位密码覆盖），等待 operator 同步并在口令未同步时于实例内 ALTER ROLE 兜底，最后验证 TCP 认证
# @author Tencent Hunyuan Hy
# @date 2027-01-01 14:32:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/76f-fix-pg-superuser-pw.sh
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

echo "===== 1. re-inject superuser secret from env (password not printed) ====="
kubectl --context "$CTX" -n "$NS" create secret generic "$CL-superuser" \
  --from-literal=username=postgres --from-literal=password="$PGPW" \
  --dry-run=client -o yaml | kubectl --context "$CTX" apply -f - 2>&1

echo "===== 2. wait operator reconcile (20s) ====="
sleep 20
has_pw=$(kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- psql -U postgres -At -c "select (rolpassword is not null)::text from pg_authid where rolname='postgres';" 2>&1)
echo "postgres_has_password=$has_pw"

echo "===== 3. fallback ALTER ROLE if operator did not sync ====="
if [ "$has_pw" != "true" ]; then
  echo "operator did not sync password, executing ALTER ROLE in primary"
  # NOTE: 用 psql 变量 :'pw' 做 SQL 字面量转义，避免密码含特殊字符破坏语句；-f - 走 stdin 才支持变量插值
  kubectl --context "$CTX" -n "$NS" exec -i "$CL-1" -c postgres -- \
    psql -U postgres -v ON_ERROR_STOP=1 -v pw="$PGPW" -f - <<'SQL'
ALTER ROLE postgres WITH PASSWORD :'pw';
SQL
  kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- psql -U postgres -At -c "select 'has_pw_after='||(rolpassword is not null) from pg_authid where rolname='postgres';" 2>&1
fi

echo "===== 4. verify TCP auth on primary (127.0.0.1) ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$PGPW" psql -h 127.0.0.1 -U postgres -d postgres -At -c "select 'tcp_primary_ok';" 2>&1
sleep 2

echo "===== 5. verify via -rw and -ro services using app secret user ====="
APPPASS=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.password}' | base64 -d)
SUP=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-superuser" -o jsonpath='{.data.password}' | base64 -d)
echo "secret_superuser_matches_env=$([ "$SUP" = "$PGPW" ] && echo yes || echo no) app_pw_len=${#APPPASS}"
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$PGPW" psql -h "$CL-rw" -U postgres -d traffic -At -c "select 'rw_ok';" 2>&1
echo "app_user_auth_via_rw:"
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$APPPASS" psql -h "$CL-rw" -U postgres -d traffic -At -c "select 'app_rw_ok';" 2>&1
unset PGPW SUP APPPASS
