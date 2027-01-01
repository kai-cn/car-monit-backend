#!/usr/bin/env bash
# @description 查看 jl_data01.ods_rt_szdn_snapshot_flow_addcode 的列定义与一行样本，作为构造端到端测试报文依据
# @author Tencent Hunyuan Hy
# @date 2027-01-02 08:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/163-sample-ods-row.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
PG_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha,role=primary -o jsonpath='{.items[0].metadata.name}')
echo "pg_primary=$PG_POD"
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
  psql -U postgres -d traffic -Atc "select column_name||':'||data_type||':'||is_nullable from information_schema.columns where table_schema='jl_data01' and table_name='ods_rt_szdn_snapshot_flow_addcode' order by ordinal_position" 2>&1
echo "--- sample row (json) ---"
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
  psql -U postgres -d traffic -Atc "select row_to_json(t) from (select * from jl_data01.ods_rt_szdn_snapshot_flow_addcode limit 1) t" 2>&1
