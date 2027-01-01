#!/usr/bin/env bash
# @description 排查 CNPG 服务密码认证失败：检查 pg_hba、secret 键与长度、127.0.0.1 本地认证
# @author Tencent Hunyuan Hy
# @date 2027-01-01 14:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/76c-diag-pg-auth.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha

echo "===== secret keys ====="
for s in "$CL-superuser" "$CL-app"; do
  echo "--- $s"
  kubectl --context "$CTX" -n "$NS" get secret "$s" -o json 2>/dev/null | grep -o '"[a-z_-]*": *"[A-Za-z0-9+/=]*"' | sed 's/": *"\(.\{6\}\).*/" \1.../' || true
  pw=$(kubectl --context "$CTX" -n "$NS" get secret "$s" -o jsonpath='{.data.password}' 2>/dev/null | base64 -d 2>/dev/null)
  echo "password_length=${#pw}"
done

echo
echo "===== pg_hba.conf (non-comment) ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- sh -c 'grep -v "^#" /var/lib/postgresql/data/pgdata/pg_hba.conf | grep -v "^$"' 2>&1

echo
echo "===== localhost tcp auth test with app secret ====="
APPPASS=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.password}' | base64 -d)
SUPPASS=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-superuser" -o jsonpath='{.data.password}' | base64 -d)
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$APPPASS" psql -h 127.0.0.1 -U postgres -d postgres -At -c "select 'app_pw_ok'" 2>&1
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$SUPPASS" psql -h 127.0.0.1 -U postgres -d postgres -At -c "select 'super_pw_ok'" 2>&1

echo
echo "===== role password hashes present? ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- psql -U postgres -At -c "select rolname, rolpassword is not null as has_pw, left(rolpassword,10) from pg_authid where rolname in ('postgres');" 2>&1

echo
echo "===== password_encryption ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- psql -U postgres -At -c "show password_encryption;" 2>&1
