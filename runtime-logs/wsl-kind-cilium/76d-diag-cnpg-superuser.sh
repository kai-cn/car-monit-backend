#!/usr/bin/env bash
# @description 排查 CNPG superuser 密码未生效：operator 日志、pg_authid 角色口令、cluster superuser 配置、secret 与 env 密码长度对比
# @author Tencent Hunyuan Hy
# @date 2027-01-01 14:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/76d-diag-cnpg-superuser.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha

echo "===== operator logs (last 30, filtered) ====="
kubectl --context "$CTX" -n cnpg-system logs deploy/cnpg-controller-manager --tail=30 2>&1 | grep -Ei 'error|warn|superuser|password|secret' | tail -20

echo
echo "===== operator logs (all last 15) ====="
kubectl --context "$CTX" -n cnpg-system logs deploy/cnpg-controller-manager --tail=15 2>&1

echo
echo "===== cluster superuser spec & conditions ====="
kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='superuser={.spec.superuser}{"\n"}superuserSecret={.spec.superuserSecret}{"\n"}' 2>&1
echo
kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{range .status.conditions[*]}{.type}={.status} {.message}{"\n"}{end}' 2>&1

echo
echo "===== pg_authid roles with passwords ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- psql -U postgres -At -c "select rolname||' has_pw='||(rolpassword is not null)||' super='||rolsuper from pg_authid order by rolname;" 2>&1

echo
echo "===== password lengths: secret vs env ====="
SUP=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-superuser" -o jsonpath='{.data.password}' | base64 -d)
APP=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.password}' | base64 -d)
ENVPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' /srv/env/wsl-prod.env 2>/dev/null | head -1 | cut -d= -f2-)
echo "secret_superuser_len=${#SUP} env_len=${#ENVPW} secret_matches_env=$([ "$SUP" = "$ENVPW" ] && echo yes || echo no)"
echo "app_pw_len=${#APP}"
echo "app_username=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.username}' | base64 -d)"
echo "app_user=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.user}' | base64 -d)"
echo "app_dbname=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.dbname}' | base64 -d)"
echo "app_host=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.host}' | base64 -d)"
echo "secret_superuser_owner=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-superuser" -o jsonpath='{.metadata.ownerReferences[0].kind}/{.metadata.ownerReferences[0].name}' 2>/dev/null)"

echo
echo "===== bootstrap initdb config ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- sh -c 'ls /controller/run 2>/dev/null | head; cat /var/lib/postgresql/data/pgdata/current.log 2>/dev/null | grep -i -E "password|superuser|initdb|role" | head -5' 2>&1
