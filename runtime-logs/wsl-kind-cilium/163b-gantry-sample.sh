#!/usr/bin/env bash
# @description 取一条可用门架字典样本（gantry_code + IP），用于构造发往 device-raw-data 的端到端测试报文
# @author Tencent Hunyuan Hy
# @date 2027-01-02 08:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/163b-gantry-sample.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
PG_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha,role=primary -o jsonpath='{.items[0].metadata.name}')
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
  psql -U postgres -d traffic -Atc "select g.gantry_code, i.ip, g.lon, g.lat from jl_data01.ods_szdn_gantry g left join jl_data01.ods_szdn_gantry_ip i on i.gantry_code=g.gantry_code where g.gantry_code is not null and i.ip is not null limit 5" 2>&1
echo "--- gantry_ip column type ---"
kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
  psql -U postgres -d traffic -Atc "select column_name||':'||data_type from information_schema.columns where table_schema='jl_data01' and table_name='ods_szdn_gantry_ip'" 2>&1
