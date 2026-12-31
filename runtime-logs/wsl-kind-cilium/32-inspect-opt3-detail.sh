#!/usr/bin/env bash
# @description 详细检查 opt3 SQL 结构/依赖扩展/分区、seed 覆盖表、carmonit 备份导出大小、front nginx 配置与 redis 配置
# @author Tencent Hunyuan Hy
# @date 2027-01-01 03:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/32-inspect-opt3-detail.sh
# @dependencies WSL 宿主 cmt-pg18 运行中
set -u
SQL_DIR=/mnt/d/work/IdeaProjects/car-monit-api/deploy/sql/opt3
echo "== opt3 schema: extensions / functions / partitions =="
grep -nE 'CREATE EXTENSION|CREATE (OR REPLACE )?FUNCTION|CREATE SCHEMA|PARTITION BY|CREATE TABLE jl_data01\.zdata_trail_fitting_v3_p' "$SQL_DIR/01_schema_jl_data01_ctl.sql" | head -40
echo "table count: $(grep -c '^CREATE TABLE' "$SQL_DIR/01_schema_jl_data01_ctl.sql")"
echo "partition leaves: $(grep -c 'CREATE TABLE jl_data01\.zdata_trail_fitting_v3_p' "$SQL_DIR/01_schema_jl_data01_ctl.sql")"
echo "citus refs: $(grep -ci citus "$SQL_DIR/01_schema_jl_data01_ctl.sql" || true)"
echo
echo "== opt3 schema table names (jl_data01) =="
grep -oE '^CREATE TABLE jl_data01\.[a-zA-Z0-9_]+' "$SQL_DIR/01_schema_jl_data01_ctl.sql" | awk '{print $3}' | sort | tr '\n' ' ' | cut -c1-1200; echo
echo
echo "== opt3 seed table insert counts =="
grep -oE 'INSERT INTO jl_data01\.[a-zA-Z0-9_]+' "$SQL_DIR/02_seed_dictionary.sql" | awk '{print $3}' | sort | uniq -c | sort -rn | head -20
echo
echo "== opt3 seed includes ctl? =="
grep -oE 'INSERT INTO ctl\.[a-zA-Z0-9_]+' "$SQL_DIR/02_seed_dictionary.sql" | sort | uniq -c | head
echo
echo "== dump carmonit schema from host PG (for backend admin tables) =="
mkdir -p /home/dev/kind-build/pg
if [ ! -s /home/dev/kind-build/pg/carmonit.sql.gz ]; then
  docker exec cmt-pg18 pg_dump -U postgres -d traffic -n carmonit --no-owner --no-privileges 2>/dev/null | gzip -c > /home/dev/kind-build/pg/carmonit.sql.gz
fi
ls -lh /home/dev/kind-build/pg/carmonit.sql.gz
echo "carmonit tables rows total:"
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select count(*) from carmonit.sys_user" 2>&1 | head -2
echo
echo "== redis config sensitive check =="
grep -cE '^\s*requirepass|^\s*masterauth' /srv/redis/etc/redis-single.conf 2>/dev/null || echo "config-not-found-or-none"
echo
echo "== front-new-ha nginx default.conf =="
cat /srv/front-new-ha/nginx/default.conf
echo
echo "== host pg dump directory mount? =="
docker inspect -f '{{range .Mounts}}{{.Source}} -> {{.Destination}} {{end}}' cmt-pg18
