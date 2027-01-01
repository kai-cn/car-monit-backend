#!/usr/bin/env bash
# @description 查看 backend/api/flink 部署的 DB 连接配置与 secret car-monit-env 中 DB 相关键名（不打印密码值）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 15:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/79-db-env.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== deployment container env names ====="
for d in car-monit-backend car-monit-api car-monit-flink-job car-monit-flink-cdc car-monit-flink-search-sync; do
  names=$(kubectl --context "$CTX" -n "$NS" get deploy "$d" -o jsonpath='{range .spec.template.spec.containers[0].env[*]}{.name}={.value}{"\n"}{end}' 2>/dev/null | grep -iE 'DB|DATASOURCE|POSTGRES|PG|JDBC|USER' || true)
  echo "--- $d"
  echo "${names:-'(none matching)'}"
done

echo
echo "===== secret car-monit-env keys (names only) ====="
kubectl --context "$CTX" -n "$NS" get secret car-monit-env -o json 2>/dev/null | grep -oE '"[A-Za-z0-9_]+":' | tr -d '":' | grep -iE 'DB|DATASOURCE|POSTGRES|PG|USER|PASSWORD|URL' | sort

echo
echo "===== secret car-monit-pg-auth keys ====="
kubectl --context "$CTX" -n "$NS" get secret car-monit-pg-auth -o jsonpath='{range $k,$v := .data}{$k}{" "}{end}{"\n"}' 2>&1 || true

echo
echo "===== old pg users/auth check ====="
kubectl --context "$CTX" -n "$NS" exec car-monit-pg18-0 -c postgres -- psql -U postgres -d traffic -At -c "select rolname||' super='||rolsuper from pg_roles where rolname not like 'pg_%' order by 1;" 2>&1
