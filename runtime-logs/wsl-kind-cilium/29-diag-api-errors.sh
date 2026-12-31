#!/usr/bin/env bash
# @description 查看 api Pod 启动后报错上下文，确认是否为既有 SQL/数据问题还是部署配置问题
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/29-diag-api-errors.sh
# @dependencies api Pod 运行中
set -u
CTX=kind-cilium-lab
echo "== api pod log error context =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-api --tail=2000 2>&1 | grep -a -B3 -A12 'character varying = smallint' | head -60 | cut -c1-230
echo
echo "== api log head (startup) =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-api --tail=4000 2>&1 | head -20 | cut -c1-200
echo
echo "== check data-related table column types =="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select table_schema,table_name,column_name,data_type from information_schema.columns where table_schema='jl_data01' and column_name in ('plate_color','vehicle_color') and table_name like 'dim_%' order by 1,2" 2>&1 | head -10
