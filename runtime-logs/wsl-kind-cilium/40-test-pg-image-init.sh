#!/usr/bin/env bash
# @description 在本机临时容器验证 pg-opt3 镜像首次启动自动初始化 opt3 schema/seed/indexes/carmonit 是否成功（等待初始化脚本全部执行完）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:28:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/40-test-pg-image-init.sh
# @dependencies car-monit/pg-opt3:kind 已构建
set -u
docker rm -f pg-opt3-test >/dev/null 2>&1 || true
docker run -d --name pg-opt3-test -e POSTGRES_PASSWORD=init-test-pw -e POSTGRES_DB=traffic car-monit/pg-opt3:kind >/dev/null
echo "waiting for init scripts to finish..."
cnt=0
for i in $(seq 1 90); do
  if docker inspect -f '{{.State.Status}}' pg-opt3-test 2>/dev/null | grep -q exited; then echo "container exited"; break; fi
  cnt=$(docker exec pg-opt3-test psql -U postgres -d traffic -Atc "select count(*) from information_schema.tables where table_schema in ('jl_data01','carmonit','ctl')" 2>/dev/null || echo 0)
  sysu=$(docker exec pg-opt3-test psql -U postgres -d traffic -Atc "select count(*) from carmonit.sys_user" 2>/dev/null || echo 0)
  if [ "${cnt:-0}" -ge 200 ] && [ "${sysu:-0}" -ge 1 ] 2>/dev/null; then break; fi
  sleep 2
done
echo "jl_data01 tables=$cnt"
echo "== init errors =="
docker logs pg-opt3-test 2>&1 | grep -iE 'error|fatal|failed' | grep -vE 'could not determine|does not exist.*referenced' | head -30 || true
echo "== table counts =="
docker exec pg-opt3-test psql -U postgres -d traffic -Atc "select table_schema, count(*) from information_schema.tables where table_schema in ('jl_data01','ctl','carmonit') group by 1 order by 1" 2>&1 | head
echo "== seed key tables =="
docker exec pg-opt3-test psql -U postgres -d traffic -Atc "select 'ods_szdn_section',count(*) from jl_data01.ods_szdn_section union all select 'ods_szdn_gantry',count(*) from jl_data01.ods_szdn_gantry union all select 'ods_szdn_toll',count(*) from jl_data01.ods_szdn_toll union all select 'opt2_code_map',count(*) from jl_data01.opt2_code_map union all select 'carmonit.sys_user',count(*) from carmonit.sys_user" 2>&1 | head
echo "== last init logs =="
docker logs pg-opt3-test 2>&1 | tail -8
docker rm -f pg-opt3-test >/dev/null 2>&1 || true
