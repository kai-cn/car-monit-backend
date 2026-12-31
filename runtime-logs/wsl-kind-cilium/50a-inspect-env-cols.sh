#!/usr/bin/env bash
# @description 查看环境变量键名（不打印值）、opt3 非空表清单与关键表结构，供全链路验收脚本构造 SQL/接口
# @author Tencent Hunyuan Hy
# @date 2027-01-01 06:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/50a-inspect-env-cols.sh
# @dependencies 集群运行中
set -u
CTX=kind-cilium-lab
echo "== env keys =="
cut -d= -f1 /srv/env/wsl-prod.env | tr '\n' ' '; echo
echo
echo "== top tables with rows =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -At -F'|' -c "
select relname, n_live_tup from pg_stat_user_tables where schemaname='jl_data01' and relname not like '%_p2025%' and relname not like '%_p2026%' and relname not like '%_p2027%' and n_live_tup > 0 order by n_live_tup desc limit 25"
echo
echo "== anchor/patch/outbox columns =="
for t in zdata_trail_cid_anchor zdata_trail_fitting_patch search_sync_outbox; do
  echo "--- $t"
  kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -At -F'|' -c "select column_name,data_type from information_schema.columns where table_schema='jl_data01' and table_name='$t' order by ordinal_position" | head -30
done
echo
echo "== sample uuids from produced tables =="
for t in ods_rt_szdn_snapshot_flow_addcode ods_lwzxsfsj_fee_records_01 ods_lwzxsfsj_fee_station_enter_01 ods_lwzxsfsj_fee_station_exit_01; do
  echo -n "$t cols-uuids: "
  kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -At -F'|' -c "select string_agg(column_name,',') from information_schema.columns where table_schema='jl_data01' and table_name='$t' and (column_name ilike '%uuid%' or column_name in ('cid','datauuid'))" 2>&1 | head -1
done
echo
echo "== trail sample =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -At -F'|' -c "select big_id, plate, point_count, trail_type, version_no, entime, extime, length(trailpoints_bin) from jl_data01.zdata_trail_fitting order by extime desc limit 3"
echo
echo "== outbox table/op distribution =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -At -F'|' -c "select table_name, op, status, count(*) from jl_data01.search_sync_outbox group by 1,2,3 order by 4 desc limit 12"
