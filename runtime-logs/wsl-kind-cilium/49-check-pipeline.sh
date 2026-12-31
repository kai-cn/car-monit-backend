#!/usr/bin/env bash
# @description 轮询 Flink 消费进度与 PG opt3 落库/Outbox/ES 状态，直到 Kafka lag 归零并输出统计
# @author Tencent Hunyuan Hy
# @date 2027-01-01 05:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/49-check-pipeline.sh
# @dependencies produce 10k Job 已完成
set -u
CTX=kind-cilium-lab
OUT=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/pipeline-10k-report.txt
GROUP=flink-trail-kind-opt3-v1
{
echo "===== opt3 10k pipeline verification $(date '+%F %T') ====="
for round in $(seq 1 24); do
  desc=$(kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server car-monit-kafka:9092 --describe --group "$GROUP" 2>/dev/null)
  # 汇总各分区 CURRENT-OFFSET / LOG-END-OFFSET / LAG
  lag=$(echo "$desc" | awk 'NR>1 && $1=="device-raw-data" {s+=$6} END{print s+0}')
  cur=$(echo "$desc" | awk 'NR>1 && $1=="device-raw-data" {s+=$4} END{print s+0}')
  end=$(echo "$desc" | awk 'NR>1 && $1=="device-raw-data" {s+=$5} END{print s+0}')
  echo "[poll $round] group=$GROUP current=$cur end=$end lag=$lag"
  if [ "$end" -gt 0 ] && [ "$lag" -eq 0 ]; then break; fi
  sleep 8
done
echo
echo "== kafka consumer group detail =="
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server car-monit-kafka:9092 --describe --group "$GROUP" 2>/dev/null
echo
echo "== PG opt3 tables & key rows =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -At -F'|' -c "
select 'zdata_trail_fitting', count(*) from jl_data01.zdata_trail_fitting
union all select 'zdata_trail_cid_anchor', count(*) from jl_data01.zdata_trail_cid_anchor
union all select 'zdata_trail_fitting_patch', count(*) from jl_data01.zdata_trail_fitting_patch
union all select 'ods_rt_szdn_snapshot_flow_addcode', count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode
union all select 'ods_lwzxsfsj_fee_records_01', count(*) from jl_data01.ods_lwzxsfsj_fee_records_01
union all select 'ods_rt_gantry_vehicle_flow', count(*) from jl_data01.ods_rt_gantry_vehicle_flow
union all select 'ods_rt_toll_station_flow', count(*) from jl_data01.ods_rt_toll_station_flow
union all select 'search_sync_outbox', count(*) from jl_data01.search_sync_outbox
" 2>&1 | head -30
echo
echo "== zdata_trail_fitting columns =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -At -F'|' -c "select column_name, data_type from information_schema.columns where table_schema='jl_data01' and table_name='zdata_trail_fitting' order by ordinal_position"
echo
echo "== version distribution =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -At -F'|' -c "select version_no, count(*), count(distinct cid) from jl_data01.zdata_trail_fitting group by 1 order by 1" 2>&1 | head -10
echo "duplicate cid groups:"
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -At -c "select count(*) from (select cid from jl_data01.zdata_trail_fitting where cid is not null group by cid having count(*)>1) t" 2>&1 | head -3
echo "patch types:"
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -At -F'|' -c "select patch_type, count(*) from jl_data01.zdata_trail_fitting_patch group by 1 order by 2 desc" 2>&1 | head -10
echo
echo "== outbox status =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -At -F'|' -c "select status, count(*) from jl_data01.search_sync_outbox group by 1 order by 2 desc" 2>&1 | head -10
echo
echo "== ES indices =="
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/_cat/indices?v'" 2>&1 | head -12
echo
echo "== flink job errors sample =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-flink-job --tail=1200 2>&1 | grep -aE 'ERROR|Exception|FAILED' | sed -E 's/^.*(ERROR|Exception)/\1/' | cut -c1-180 | sort | uniq -c | sort -rn | head -8
echo "== cdc logs errors sample =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-flink-cdc --tail=1200 2>&1 | grep -aE 'ERROR|Exception' | sed -E 's/^.*(ERROR|Exception)/\1/' | cut -c1-180 | sort | uniq -c | sort -rn | head -5
echo "== search-sync errors sample =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-flink-search-sync --tail=1200 2>&1 | grep -aE 'ERROR|Exception' | sed -E 's/^.*(ERROR|Exception)/\1/' | cut -c1-180 | sort | uniq -c | sort -rn | head -5
echo
free -h
} 2>&1 | tee "$OUT"
