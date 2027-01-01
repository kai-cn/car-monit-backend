#!/usr/bin/env bash
# @description 逐表对比旧 PG18 与 CNPG traffic 库的行数（carmonit/jl_data01/ctl 全部表），验证恢复完整性
# @author Tencent Hunyuan Hy
# @date 2027-01-01 15:47:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/80b-compare-restore.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

cat > /tmp/pg_counts_query.sql <<'SQL'
SELECT format('SELECT %L, count(*) FROM %I.%I', schemaname||'.'||tablename, schemaname, tablename)
FROM pg_tables
WHERE schemaname IN ('carmonit','jl_data01','ctl')
ORDER BY 1
\gexec
SQL

echo "===== 1. collect old pg18 counts ====="
kubectl --context "$CTX" -n "$NS" exec -i car-monit-pg18-0 -c postgres -- \
  psql -U postgres -d traffic -At -f - < /tmp/pg_counts_query.sql 2>&1 | tr -d '\r' | sort > /tmp/pg_old_counts.txt
wc -l < /tmp/pg_old_counts.txt

echo "===== 2. collect cnpg counts ====="
kubectl --context "$CTX" -n "$NS" exec -i car-monit-pg-ha-1 -c postgres -- \
  psql -U postgres -d traffic -At -f - < /tmp/pg_counts_query.sql 2>&1 | tr -d '\r' | sort > /tmp/pg_new_counts.txt
wc -l < /tmp/pg_new_counts.txt

echo "===== 3. diff (old vs new) ====="
if diff -u /tmp/pg_old_counts.txt /tmp/pg_new_counts.txt > /tmp/pg_counts.diff; then
  echo "ALL_TABLE_COUNTS_MATCH tables=$(wc -l < /tmp/pg_new_counts.txt)"
else
  echo "MISMATCH:"
  head -80 /tmp/pg_counts.diff
fi

echo "===== 4. key counts (new) ====="
grep -E '^(carmonit\.sys_user|jl_data01\.zdata_trail_fitting|jl_data01\.ods_szdn_gantry|jl_data01\.ods_szdn_toll|jl_data01\.ods_szdn_section|jl_data01\.opt2_code_map)\|' /tmp/pg_new_counts.txt

echo "===== 5. replica replay check ====="
kubectl --context "$CTX" -n "$NS" exec car-monit-pg-ha-1 -c postgres -- psql -U postgres -At -c "
select 'replica='||application_name||' state='||state||' sync='||sync_state||' sent='||sent_lsn||' replay='||replay_lsn from pg_stat_replication;" 2>&1
