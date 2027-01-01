#!/usr/bin/env bash
# @description 验证 CNPG 双实例高可用：服务/端点、主从同步复制状态、跨实例读写复制
# @author Tencent Hunyuan Hy
# @date 2027-01-01 14:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/76-verify-pg-ha.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha

echo "===== 1. cluster / pods / pvc ====="
kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster="$CL" -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pvc 2>&1 | grep -E 'NAME|pg-ha'

echo
echo "===== 2. services & endpoints ====="
kubectl --context "$CTX" -n "$NS" get svc 2>&1 | grep -E 'NAME|pg-ha'
for s in "$CL-rw" "$CL-ro" "$CL-r"; do
  ep=$(kubectl --context "$CTX" -n "$NS" get endpoints "$s" -o jsonpath='{range .subsets[*]}{range .addresses[*]}{.ip}:{.targetRef.name}{" "}{end}{end}' 2>/dev/null)
  echo "$s -> ${ep:-<empty>}"
done

echo
echo "===== 3. primary identity & sync replication ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- psql -U postgres -At -c "
select 'primary='||current_setting('server_version')||' role='||case when pg_is_in_recovery() then 'standby' else 'primary' end;
select 'sync_standby_names='||current_setting('synchronous_standby_names');
select 'synchronous_commit='||current_setting('synchronous_commit');
select 'replica='||application_name||' state='||state||' sync='||sync_state||' sent_lsn='||sent_lsn||' replay_lsn='||replay_lsn from pg_stat_replication;
" 2>&1

echo
echo "===== 4. replica identity ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-2" -c postgres -- psql -U postgres -At -c "
select 'replica role='||case when pg_is_in_recovery() then 'standby' else 'primary' end||' received_lsn='||pg_last_wal_receive_lsn()||' replayed_lsn='||pg_last_wal_replay_lsn();
" 2>&1

echo
echo "===== 5. write on primary then read on replica via -ro service ====="
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- psql -U postgres -At -c "
create table if not exists ha_probe(id serial primary key, note text, ts timestamptz default now());
insert into ha_probe(note) values ('from-primary-'||to_char(now(),'YYYYMMDDHH24MISS'));
" 2>&1
sleep 2
kubectl --context "$CTX" -n "$NS" exec "$CL-1" -c postgres -- env PGPASSWORD="$(kubectl --context "$CTX" -n "$NS" get secret "$CL-superuser" -o jsonpath='{.data.password}' | base64 -d)" psql -h "$CL-ro" -U postgres -d postgres -At -c "select 'ro_read='||note||' ts='||ts from ha_probe order by id desc limit 1;" 2>&1

echo
echo "===== 6. app secret (auto-generated) ====="
kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='username={.data.username}{"\n"}dbname={.data.dbname}{"\n"}' 2>&1 | sed 's/username=.*/username=<present>/;s/dbname=.*/dbname=<present>/'
echo
