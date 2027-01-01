#!/usr/bin/env bash
# @description 检查 CNPG 相关 Secret 名称与键（不打印口令），并用正确凭据复测 -ro 服务读取
# @author Tencent Hunyuan Hy
# @date 2027-01-01 14:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/76b-check-pg-secrets.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha

echo "===== secrets ====="
kubectl --context "$CTX" -n "$NS" get secrets 2>&1 | grep -E 'NAME|pg-ha'
for s in "$CL-superuser" "$CL-app"; do
  echo "--- $s keys ---"
  kubectl --context "$CTX" -n "$NS" get secret "$s" -o jsonpath='{range $k,$v := .data}{$k}{" "}{end}{"\n"}' 2>&1
  echo "username=$(kubectl --context "$CTX" -n "$NS" get secret "$s" -o jsonpath='{.data.username}' 2>/dev/null | base64 -d 2>/dev/null)"
done

echo
echo "===== read via -ro using app user ====="
APPUSER=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.username}' | base64 -d)
APPPASS=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.password}' | base64 -d)
APPDB=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.dbname}' | base64 -d)
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$APPPASS" psql -h "$CL-ro" -U "$APPUSER" -d "$APPDB" -At -c "select 'ro_read='||note from public.ha_probe order by id desc limit 1;" 2>&1

echo
echo "===== write via -rw using app user ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$APPPASS" psql -h "$CL-rw" -U "$APPUSER" -d "$APPDB" -At -c "insert into public.ha_probe(note) values ('via-rw-'||to_char(now(),'YYYYMMDDHH24MISS')) returning id;" 2>&1
sleep 2
echo "===== re-read via -ro ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$APPPASS" psql -h "$CL-ro" -U "$APPUSER" -d "$APPDB" -At -c "select 'ro_read='||id||':'||note from public.ha_probe order by id desc limit 2;" 2>&1
