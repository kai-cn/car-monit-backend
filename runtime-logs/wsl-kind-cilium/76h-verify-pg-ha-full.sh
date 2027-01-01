#!/usr/bin/env bash
# @description CNPG 高可用完整验证：服务端点、同步复制状态、superuser/app 认证（-rw/-ro）、主写从读数据复制
# @author Tencent Hunyuan Hy
# @date 2027-01-01 14:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/76h-verify-pg-ha-full.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha
ENV_FILE=/srv/env/wsl-prod.env

PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' "$ENV_FILE" | head -1 | cut -d= -f2-)

echo "===== 1. cluster / pods / pvc ====="
kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pods -l "cnpg.io/cluster=$CL" -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pvc 2>&1 | grep -E 'NAME|pg-ha'

echo
echo "===== 2. services & endpoints ====="
for s in "$CL-rw" "$CL-ro" "$CL-r"; do
  ep=$(kubectl --context "$CTX" -n "$NS" get endpoints "$s" -o jsonpath='{range .subsets[*]}{range .addresses[*]}{.ip}:{.targetRef.name}{" "}{end}{end}' 2>/dev/null)
  echo "$s -> ${ep:-<empty>}"
done

echo
echo "===== 3. primary: sync replication & roles ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- psql -U postgres -At -c "
select 'role='||case when pg_is_in_recovery() then 'standby' else 'primary' end||' version='||current_setting('server_version');
select 'synchronous_standby_names='||current_setting('synchronous_standby_names');
select 'synchronous_commit='||current_setting('synchronous_commit');
select 'replica='||application_name||' state='||state||' sync='||sync_state||' sent='||sent_lsn||' replay='||replay_lsn from pg_stat_replication;
select 'role '||rolname||' has_pw='||(rolpassword is not null)||' super='||rolsuper from pg_authid where rolname in ('postgres','app');
" 2>&1

echo
echo "===== 4. app secret identity ====="
echo "username=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.username}' | base64 -d) dbname=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.dbname}' | base64 -d) host=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.host}' | base64 -d)"
echo "superuser_secret_matches_env=$([ "$(kubectl --context "$CTX" -n "$NS" get secret "$CL-superuser" -o jsonpath='{.data.password}' | base64 -d)" = "$PGPW" ] && echo yes || echo no)"

echo
echo "===== 5. superuser auth via -rw (from primary pod) ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$PGPW" psql -h "$CL-rw" -U postgres -d traffic -At -c "select 'superuser_rw_ok';" 2>&1

APPUSER=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.username}' | base64 -d)
APPPASS=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.password}' | base64 -d)
APPDB=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.dbname}' | base64 -d)

echo
echo "===== 6. app auth via -rw, write, then read via -ro ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$APPPASS" psql -h "$CL-rw" -U "$APPUSER" -d "$APPDB" -At -c "create table if not exists ha_probe(id serial primary key, note text, ts timestamptz default now()); insert into ha_probe(note) values ('ha-'||to_char(now(),'YYYYMMDDHH24MISS')); select 'count='||count(*) from ha_probe;" 2>&1
sleep 2
echo "--- read via -ro ---"
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$APPPASS" psql -h "$CL-ro" -U "$APPUSER" -d "$APPDB" -At -c "select 'ro_read='||id||':'||note from ha_probe order by id desc limit 1;" 2>&1

echo
echo "===== 7. replica identity ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-2" -c postgres -- psql -U postgres -At -c "select 'replica role='||case when pg_is_in_recovery() then 'standby' else 'primary' end||' replay='||pg_last_wal_replay_lsn();" 2>&1
unset PGPW APPUSER APPPASS APPDB
